using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

public class CeilingCollapse : MonoBehaviour
{
    private enum Phase { Idle, Warning, Dust, Falling, Physics, Done }

    private class Chunk
    {
        public Transform root;
        public MeshCollider[] colliders;
        public Rigidbody[] bodies;
        public Vector3 home;
        public Vector3 landPoint;
        public Quaternion fallRotation;
        public Quaternion landRotation;
        public float radius;
        public float startTime;
        public float phaseTime;
        public float dustDebt;
        public float fallSpeed;
        public bool hasGround;
        public Phase phase;
    }

    private const int PlacementTries = 20;
    private const float ChunkGap = 0.3f;
    private const float RestSag = 0.04f;
    private const float WarningSag = 0.18f;
    private const float HoleOffset = 0.01f;
    private const float HoleMargin = 0.08f;
    private const float TrembleAngle = 1.5f;
    private const float MinFallHeight = 1.5f;
    private const float FootprintScale = 0.7f;
    private const float LandYaw = 15f;
    private const float ScatterSpin = 2f;
    private const float MaxDepenetration = 2f;

    [Header("Generation")]
    [SerializeField] private Vector2Int chunkCount = new Vector2Int(3, 6);
    [Tooltip("Width and length of the zone. It starts at this object and goes forward.")]
    [SerializeField] private Vector2 areaSize = new Vector2(8f, 34f);
    [SerializeField] private Vector2 chunkRadius = new Vector2(0.8f, 1.8f);
    [SerializeField] private Vector2 chunkThickness = new Vector2(0.4f, 0.9f);
    [SerializeField] private Material chunkMaterial;
    [SerializeField] private Material holeMaterial;
    [SerializeField, Min(0.001f)] private float uvScale = 0.125f;
    [Tooltip("Parent for the chunks. Debris gets the layer of this object.")]
    [SerializeField] private Transform chunkRoot;

    [Header("Timing")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("How fast the collapse spreads away from the player, meters per second.")]
    [SerializeField, Min(0.1f)] private float waveSpeed = 25f;
    [SerializeField, Min(0f)] private float warningTime = 0.5f;
    [SerializeField, Min(0f)] private float dustTime = 0.7f;

    [Header("Fall")]
    [SerializeField, Min(0.1f)] private float gravity = 20f;
    [SerializeField] private Vector2 playerSpeedRange = new Vector2(6f, 22f);
    [Tooltip("Speed of the whole sequence at the slowest and the fastest player speed.")]
    [SerializeField] private Vector2 timeScaleRange = new Vector2(1f, 2.5f);
    [SerializeField] private LayerMask landingMask = ~0;
    [SerializeField, Min(1f)] private float maxFallDistance = 30f;

    [Header("Break")]
    [SerializeField, Range(0f, 1f)] private float breakChance = 0.7f;
    [SerializeField] private Vector2Int fragmentCount = new Vector2Int(2, 4);
    [Tooltip("How fast the pieces fly apart on impact, meters per second.")]
    [SerializeField, Min(0f)] private float scatterSpeed = 2.5f;
    [Tooltip("Seconds of physics after the impact, then the debris freezes. 0 turns the physics off.")]
    [SerializeField, Min(0f)] private float physicsTime = 1f;

    [Header("Effects")]
    [SerializeField] private ParticleSystem dustParticles;
    [SerializeField, Min(0f)] private float dustRate = 60f;
    [SerializeField] private ParticleSystem impactParticles;
    [SerializeField, Min(0)] private int impactBurst = 30;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip detachSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField, Min(0.01f)] private float shakeDuration = 0.25f;
    [SerializeField, Min(0f)] private float shakeMagnitude = 0.15f;
    [SerializeField, Min(0.1f)] private float shakeRange = 25f;

    // Raised when a chunk hits the ground: impact point and chunk radius.
    public event Action<Vector3, float> ChunkLanded;

    private readonly List<Mesh> meshes = new List<Mesh>();
    private Chunk[] chunks;
    private PlayerController player;
    private CameraShake cameraShake;
    private ParticleSystem.EmitParams emitParams;
    private Quaternion baseRotation;
    private float clock;
    private bool triggered;

    private void Start()
    {
        if (chunkRoot == null)
            chunkRoot = transform;

        baseRotation = transform.rotation;
        emitParams.applyShapeToPosition = true;

        Generate();

        // Update only runs while something is falling.
        enabled = false;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < meshes.Count; i++)
            Destroy(meshes[i]);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || chunks == null || !other.CompareTag(playerTag))
            return;

        triggered = true;
        player = other.GetComponentInParent<PlayerController>();

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
            mainCamera.TryGetComponent(out cameraShake);

        // Chunks closer to the player start earlier.
        Vector3 origin = other.transform.position;
        for (int i = 0; i < chunks.Length; i++)
        {
            Vector3 offset = chunks[i].home - origin;
            offset.y = 0f;
            chunks[i].startTime = offset.magnitude / waveSpeed;
        }

        clock = 0f;
        enabled = true;
    }

    private void Update()
    {
        float scale = timeScaleRange.x;
        if (player != null)
        {
            float speed = Mathf.InverseLerp(playerSpeedRange.x, playerSpeedRange.y, player.currentSpeed);
            scale = Mathf.Lerp(timeScaleRange.x, timeScaleRange.y, speed);
        }

        float delta = Time.deltaTime * scale;
        clock += delta;

        bool busy = false;
        for (int i = 0; i < chunks.Length; i++)
        {
            if (chunks[i].phase == Phase.Done)
                continue;

            busy = true;
            UpdateChunk(chunks[i], delta);
        }

        if (!busy)
            enabled = false;
    }

    private void UpdateChunk(Chunk chunk, float delta)
    {
        switch (chunk.phase)
        {
            case Phase.Idle:
                if (clock >= chunk.startTime)
                    Wake(chunk);
                break;

            case Phase.Warning:
                chunk.phaseTime += delta;
                Tremble(chunk, warningTime > 0f ? Mathf.Clamp01(chunk.phaseTime / warningTime) : 1f);

                if (chunk.phaseTime >= warningTime)
                {
                    chunk.phase = Phase.Dust;
                    chunk.phaseTime = 0f;
                }
                break;

            case Phase.Dust:
                chunk.phaseTime += delta;
                Tremble(chunk, 1f);
                EmitDust(chunk, delta);

                if (chunk.phaseTime >= dustTime)
                    Detach(chunk);
                break;

            case Phase.Falling:
                Fall(chunk, delta);
                break;

            case Phase.Physics:
                // Physics runs in real time, the player speed does not change it.
                chunk.phaseTime += Time.deltaTime;

                if (chunk.phaseTime >= physicsTime)
                    Freeze(chunk);
                break;
        }
    }

    private void Wake(Chunk chunk)
    {
        // Something stands right under the ceiling here, like a wall. The chunk stays.
        float half = chunk.radius * FootprintScale;
        Vector3 center = chunk.home + Vector3.down * (MinFallHeight * 0.5f + RestSag);
        Vector3 halfExtents = new Vector3(half, MinFallHeight * 0.5f, half);

        if (Physics.CheckBox(center, halfExtents, baseRotation, landingMask, QueryTriggerInteraction.Ignore))
        {
            chunk.phase = Phase.Done;
            return;
        }

        chunk.hasGround = Physics.Raycast(chunk.home, Vector3.down, out RaycastHit hit, maxFallDistance, landingMask, QueryTriggerInteraction.Ignore);

        if (chunk.hasGround)
        {
            Quaternion yaw = Quaternion.Euler(0f, Random.Range(-LandYaw, LandYaw), 0f);
            chunk.landPoint = hit.point;
            chunk.landRotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * baseRotation * yaw;
        }

        chunk.phase = Phase.Warning;
    }

    private void Tremble(Chunk chunk, float amount)
    {
        Vector3 position = chunk.home;
        position.y -= WarningSag * amount;

        float angle = TrembleAngle * amount;
        Quaternion tilt = Quaternion.Euler(Random.Range(-angle, angle), 0f, Random.Range(-angle, angle));
        chunk.root.SetPositionAndRotation(position, baseRotation * tilt);
    }

    private void EmitDust(Chunk chunk, float delta)
    {
        chunk.dustDebt += dustRate * delta;

        int count = (int)chunk.dustDebt;
        if (count <= 0)
            return;

        chunk.dustDebt -= count;
        Emit(dustParticles, chunk.root.position, count);
    }

    private void Detach(Chunk chunk)
    {
        chunk.phase = Phase.Falling;
        chunk.fallSpeed = 0f;
        chunk.fallRotation = chunk.root.rotation;

        PlaySound(detachSound, chunk.root.position);
    }

    private void Fall(Chunk chunk, float delta)
    {
        chunk.fallSpeed += gravity * delta;

        Vector3 position = chunk.root.position;
        position.y -= chunk.fallSpeed * delta;

        if (!chunk.hasGround)
        {
            chunk.root.position = position;

            if (chunk.home.y - position.y > maxFallDistance)
            {
                chunk.root.gameObject.SetActive(false);
                chunk.phase = Phase.Done;
            }
            return;
        }

        if (position.y <= chunk.landPoint.y)
        {
            Land(chunk);
            return;
        }

        float height = Mathf.Max(0.01f, chunk.home.y - chunk.landPoint.y);
        float progress = 1f - (position.y - chunk.landPoint.y) / height;
        chunk.root.SetPositionAndRotation(position, Quaternion.Slerp(chunk.fallRotation, chunk.landRotation, progress));
    }

    private void Land(Chunk chunk)
    {
        Vector3 point = chunk.landPoint;
        chunk.root.SetPositionAndRotation(point, chunk.landRotation);

        PlaySound(impactSound, point);
        Emit(impactParticles, point, impactBurst);
        Shake(point);
        ChunkLanded?.Invoke(point, chunk.radius);

        for (int i = 0; i < chunk.colliders.Length; i++)
            chunk.colliders[i].enabled = true;

        if (physicsTime <= 0f)
        {
            chunk.phase = Phase.Done;
            return;
        }

        // A broken chunk has a body per fragment, they fly away from the impact point.
        // A whole chunk has one body, it only hops a little.
        for (int i = 0; i < chunk.bodies.Length; i++)
        {
            Rigidbody body = chunk.bodies[i];
            Vector3 away = body.transform.position - point;
            away.y = 0f;

            body.isKinematic = false;
            body.linearVelocity = away.normalized * (scatterSpeed * Random.Range(0.5f, 1f)) + Vector3.up * (scatterSpeed * 0.5f);
            body.angularVelocity = Random.insideUnitSphere * ScatterSpin;
        }

        chunk.phase = Phase.Physics;
        chunk.phaseTime = 0f;
    }

    private void Freeze(Chunk chunk)
    {
        for (int i = 0; i < chunk.bodies.Length; i++)
            chunk.bodies[i].isKinematic = true;

        chunk.phase = Phase.Done;
    }

    private void Emit(ParticleSystem particles, Vector3 position, int count)
    {
        if (particles == null || count <= 0)
            return;

        emitParams.position = position;
        particles.Emit(emitParams, count);
    }

    private void PlaySound(AudioClip clip, Vector3 position)
    {
        if (clip == null || audioSource == null)
            return;

        audioSource.transform.position = position;
        audioSource.PlayOneShot(clip);
    }

    private void Shake(Vector3 position)
    {
        // Restarting CameraShake mid shake shifts the camera, so wait for it to finish.
        if (cameraShake == null || !cameraShake.isActiveAndEnabled || cameraShake.IsShaking())
            return;

        float distance = Vector3.Distance(cameraShake.transform.position, position);
        float strength = 1f - Mathf.Clamp01(distance / shakeRange);

        if (strength > 0f)
            cameraShake.Shake(shakeDuration, shakeMagnitude * strength);
    }

    private void Generate()
    {
        int target = Mathf.Max(0, Random.Range(chunkCount.x, chunkCount.y + 1));

        List<Chunk> built = new List<Chunk>(target);
        List<Vector2[]> outlines = new List<Vector2[]>(target);
        List<Vector3> centers = new List<Vector3>(target);
        List<Vector2> polygon = new List<Vector2>();

        for (int i = 0; i < target; i++)
        {
            float radius = Random.Range(chunkRadius.x, chunkRadius.y);
            if (!TryFindSpot(radius, built, centers, out Vector3 center))
                continue;

            Vector2[] outline = CeilingChunkBuilder.CreateOutline(radius);
            built.Add(CreateChunk(center, radius, outline, polygon));
            outlines.Add(outline);
            centers.Add(center);
        }

        chunks = built.ToArray();

        if (holeMaterial != null && outlines.Count > 0)
            CreateHoles(outlines, centers);
    }

    private bool TryFindSpot(float radius, List<Chunk> built, List<Vector3> centers, out Vector3 center)
    {
        float halfWidth = areaSize.x * 0.5f - radius;
        float length = areaSize.y - radius;
        center = Vector3.zero;

        if (halfWidth < 0f || length < radius)
            return false;

        for (int attempt = 0; attempt < PlacementTries; attempt++)
        {
            center = new Vector3(Random.Range(-halfWidth, halfWidth), 0f, Random.Range(radius, length));

            bool free = true;
            for (int i = 0; i < centers.Count; i++)
            {
                float gap = radius + built[i].radius + ChunkGap;
                if ((centers[i] - center).sqrMagnitude < gap * gap)
                {
                    free = false;
                    break;
                }
            }

            if (free)
                return true;
        }

        return false;
    }

    private Chunk CreateChunk(Vector3 center, float radius, Vector2[] outline, List<Vector2> polygon)
    {
        float thickness = Mathf.Max(0.05f, Random.Range(chunkThickness.x, chunkThickness.y));
        int layer = chunkRoot.gameObject.layer;
        int count = outline.Length;
        int pieces = Mathf.Clamp(Random.Range(fragmentCount.x, fragmentCount.y + 1), 1, count);
        int first = Random.Range(0, count);
        bool breaks = pieces > 1 && Random.value < breakChance;
        Vector2 uvOrigin = new Vector2(center.x, center.z);

        GameObject rootObject = new GameObject("Chunk");
        rootObject.layer = layer;

        Chunk chunk = new Chunk();
        chunk.root = rootObject.transform;
        chunk.radius = radius;
        chunk.home = transform.TransformPoint(center + Vector3.down * RestSag);
        chunk.colliders = new MeshCollider[pieces];
        chunk.bodies = new Rigidbody[breaks ? pieces : 1];

        chunk.root.SetParent(chunkRoot, false);
        chunk.root.SetPositionAndRotation(chunk.home, baseRotation);

        // A chunk that stays whole is one body with all the fragment colliders.
        if (!breaks)
            chunk.bodies[0] = AddBody(rootObject);

        // Cracks go from the center to the outline, every wedge is one fragment.
        for (int i = 0; i < pieces; i++)
        {
            int from = first + i * count / pieces;
            int to = first + (i + 1) * count / pieces;

            polygon.Clear();
            polygon.Add(Vector2.zero);

            Vector2 pivot = Vector2.zero;
            for (int j = from; j <= to; j++)
            {
                Vector2 point = outline[j % count];
                polygon.Add(point);
                pivot += point;
            }
            pivot /= polygon.Count;

            Mesh mesh = CeilingChunkBuilder.CreatePrism(polygon, pivot, thickness, uvOrigin, uvScale);
            meshes.Add(mesh);

            GameObject piece = new GameObject("Fragment");
            piece.layer = layer;
            piece.transform.SetParent(chunk.root, false);
            piece.transform.localPosition = new Vector3(pivot.x, 0f, pivot.y);

            // The hull is baked now, so turning the collider on at the impact costs nothing.
            Physics.BakeMesh(mesh.GetInstanceID(), true);

            // Stays off until the chunk hits the ground.
            MeshCollider hull = piece.AddComponent<MeshCollider>();
            hull.enabled = false;
            hull.convex = true;
            hull.sharedMesh = mesh;

            piece.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer meshRenderer = piece.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = chunkMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;

            chunk.colliders[i] = hull;

            if (breaks)
                chunk.bodies[i] = AddBody(piece);
        }

        return chunk;
    }

    private static Rigidbody AddBody(GameObject target)
    {
        // Kinematic until the impact and again after the debris settles.
        Rigidbody body = target.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.maxDepenetrationVelocity = MaxDepenetration;
        return body;
    }

    private void CreateHoles(List<Vector2[]> outlines, List<Vector3> centers)
    {
        Mesh mesh = CeilingChunkBuilder.CreateHoles(outlines, centers, HoleMargin, uvScale);
        meshes.Add(mesh);

        GameObject holes = new GameObject("Holes");
        holes.transform.SetParent(transform, false);
        holes.transform.localPosition = Vector3.down * HoleOffset;

        holes.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer meshRenderer = holes.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = holeMaterial;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(new Vector3(0f, 0f, areaSize.y * 0.5f), new Vector3(areaSize.x, 0f, areaSize.y));
    }
}
