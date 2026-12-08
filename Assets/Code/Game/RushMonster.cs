using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class RushMonster : MonoBehaviour
{
    public enum Role { None, SpawnTrigger, DespawnTrigger, Monster }
    private enum State { Waiting, Chasing, PassingBy, Vanishing }

    [SerializeField] private Role role = Role.Monster;
    [SerializeField] private GameObject rushPrefab;
    [SerializeField] private float speed = 11f;
    [SerializeField] private float catchRadius = 1.5f;
    [SerializeField, HideInInspector] private AudioClip rumbleClip;
    [SerializeField, HideInInspector] private AudioClip staticClip;

    private static RushMonster active;
    private static Texture2D noiseTexture;

    private bool triggered;
    private State state;
    private CharacterController player;
    private int mask;
    private readonly List<Vector3> trail = new List<Vector3>();
    private int trailIndex;
    private Vector3 lastPoint;
    private float timer;
    private float currentSpeed;
    private Vector3 passDirection;
    private float threat;
    private Transform cam;
    private Transform model;
    private Vector3 modelPosition;
    private Light glow;
    private GameObject screen;
    private RawImage noise;
    private readonly List<Image> bars = new List<Image>();
    private readonly Dictionary<Light, float> lights = new Dictionary<Light, float>();
    private AudioSource rumble;
    private AudioSource hiss;

    private Vector3 PlayerPoint => player.bounds.center;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }

        if (role == Role.SpawnTrigger && rushPrefab != null && active == null && !triggered)
        {
            triggered = true;
            Instantiate(rushPrefab).GetComponent<RushMonster>().BeginChase(other.GetComponent<CharacterController>());
        }
        else if (role == Role.DespawnTrigger && active != null)
        {
            active.StartPassBy();
        }
    }

    private void BeginChase(CharacterController target)
    {
        active = this;
        role = Role.Monster;
        player = target;
        mask = ~((1 << 2) | (1 << 5) | (1 << target.gameObject.layer));
        currentSpeed = speed;
        timer = 1.5f;

        Vector3 back = Vector3.ProjectOnPlane(-target.transform.forward, Vector3.up).normalized;
        float distance = Physics.SphereCast(PlayerPoint, 0.5f, back, out RaycastHit hit, 20f, mask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hit.distance - 0.1f) : 20f;
        transform.position = GetFlightPoint(PlayerPoint + back * distance, back);
        transform.rotation = Quaternion.LookRotation(-back);
        lastPoint = PlayerPoint;
        trail.Add(GetFlightPoint(lastPoint, -back));

        cam = Camera.main.transform;
        model = transform.GetChild(0);
        modelPosition = model.localPosition;
        glow = GetComponentInChildren<Light>();
        foreach (Light levelLight in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (levelLight != glow && levelLight.type != LightType.Directional)
            {
                lights[levelLight] = levelLight.intensity;
            }
        }

        CreateScreenStatic();
        rumble = CreateAudio(gameObject, rumbleClip, 1f);
        hiss = CreateAudio(screen, staticClip, 0f);
    }

    private void OnDestroy()
    {
        if (active == this)
        {
            active = null;
        }
        foreach (KeyValuePair<Light, float> entry in lights)
        {
            if (entry.Key != null)
            {
                entry.Key.intensity = entry.Value;
            }
        }
        Destroy(screen);
    }

    private void Update()
    {
        if (player == null)
        {
            return;
        }

        if (state == State.Waiting)
        {
            RecordTrail();
            Face(PlayerPoint - transform.position);
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                state = State.Chasing;
            }
        }
        else if (state == State.Chasing)
        {
            RecordTrail();
            float target = Vector3.Distance(transform.position, PlayerPoint) > 40f ? speed + 4f : speed;
            currentSpeed = Mathf.MoveTowards(currentSpeed, target, 8f * Time.deltaTime);
            TakeShortcut();
            Fly(currentSpeed * Time.deltaTime, true);
            if (Vector3.Distance(transform.position, PlayerPoint) <= catchRadius)
            {
                Debug.Log("died");
                StartVanish();
            }
        }
        else if (state == State.PassingBy)
        {
            UpdatePassBy();
        }
        else
        {
            timer += Time.deltaTime * 2f;
            transform.position += transform.forward * currentSpeed * (1f - timer) * Time.deltaTime;
            transform.localScale = Vector3.one * Mathf.Max(0f, 1f - timer * timer);
            if (timer >= 1f)
            {
                Destroy(gameObject);
            }
        }

        UpdateFear();
    }

    private void LateUpdate()
    {
        if (player != null && threat > 0.001f)
        {
            float time = Time.time * 30f;
            float angle = 3f * threat * threat;
            cam.localRotation *= Quaternion.Euler(
                (Mathf.PerlinNoise(time, 0.3f) * 2f - 1f) * angle,
                (Mathf.PerlinNoise(0.7f, time) * 2f - 1f) * angle,
                (Mathf.PerlinNoise(time, time * 0.5f) * 2f - 1f) * angle * 1.5f);
        }
    }

    private void RecordTrail()
    {
        Vector3 point = PlayerPoint;
        if ((point - lastPoint).sqrMagnitude < 1f)
        {
            return;
        }

        Vector3 centered = GetFlightPoint(point, point - lastPoint);
        Vector3 previous = trail.Count > 0 ? trail[trail.Count - 1] : transform.position;
        trail.Add(IsClear(previous, centered) ? centered : point);
        lastPoint = point;
    }

    // Middle of the corridor, 2 m above the floor.
    private Vector3 GetFlightPoint(Vector3 point, Vector3 direction)
    {
        Vector3 result = point;
        if (Physics.Raycast(point, Vector3.down, out RaycastHit floor, 6f, mask, QueryTriggerInteraction.Ignore))
        {
            result.y = floor.point.y + 2f;
            if (Physics.Raycast(floor.point + Vector3.up * 0.05f, Vector3.up, out RaycastHit ceiling, 2.5f, mask, QueryTriggerInteraction.Ignore))
            {
                result.y = Mathf.Max(ceiling.point.y - 0.6f, floor.point.y + 0.6f);
            }
        }

        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
        if (Physics.Raycast(result, right, out RaycastHit r, 12f, mask, QueryTriggerInteraction.Ignore) &&
            Physics.Raycast(result, -right, out RaycastHit l, 12f, mask, QueryTriggerInteraction.Ignore))
        {
            result += right * ((r.distance - l.distance) * 0.5f);
        }

        bool blocked = Physics.CheckSphere(result, 0.5f, mask, QueryTriggerInteraction.Ignore);
        return blocked || !IsClear(point, result) ? point : result;
    }

    private bool IsClear(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        return delta.magnitude < 0.01f || !Physics.SphereCast(from, 0.5f, delta.normalized, out _, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
    }

    // Skip to the farthest trail point that can be reached in a straight line.
    private void TakeShortcut()
    {
        for (int i = trail.Count - 1; i > trailIndex; i--)
        {
            if ((i == trail.Count - 1 || i <= trailIndex + 12) && IsClear(transform.position, trail[i]))
            {
                trailIndex = i;
                return;
            }
        }
    }

    // Flies along the trail point by point; returns the unused distance.
    private float Fly(float step, bool followPlayer)
    {
        Vector3 position = transform.position;
        Vector3 direction = transform.forward;
        while (step > 0f && (trailIndex < trail.Count || followPlayer))
        {
            Vector3 target = trailIndex < trail.Count ? trail[trailIndex] : PlayerPoint;
            float distance = Vector3.Distance(position, target);
            if (distance > 0.0001f)
            {
                direction = (target - position) / distance;
            }
            if (distance > step || trailIndex >= trail.Count)
            {
                position = Vector3.MoveTowards(position, target, step);
                step = 0f;
                break;
            }
            position = target;
            step -= distance;
            trailIndex++;
        }

        transform.position = position;
        Face(direction);
        if (trailIndex > 64)
        {
            trail.RemoveRange(0, trailIndex);
            trailIndex = 0;
        }
        return step;
    }

    private void Face(Vector3 direction)
    {
        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10f * Time.deltaTime);
        }
    }

    // Player hid: forget the steps into the hiding spot, fly on down the corridor, vanish.
    private void StartPassBy()
    {
        if (state == State.PassingBy || state == State.Vanishing)
        {
            return;
        }

        int cut = Mathf.Max(trailIndex, trail.Count - 3);
        trail.RemoveRange(cut, trail.Count - cut);
        Vector3 from = trail.Count > 1 ? trail[Mathf.Max(0, trail.Count - 6)] : transform.position;
        Vector3 to = trail.Count > 0 ? trail[trail.Count - 1] : transform.position + transform.forward;
        passDirection = (to - from).sqrMagnitude > 0.01f ? (to - from).normalized : transform.forward;
        timer = 0f;
        state = State.PassingBy;
    }

    private void UpdatePassBy()
    {
        currentSpeed = Mathf.MoveTowards(currentSpeed, 45f, 60f * Time.deltaTime);
        TakeShortcut();
        float step = Fly(currentSpeed * Time.deltaTime, false);
        if (step <= 0f)
        {
            return;
        }

        bool wallAhead = Physics.SphereCast(transform.position, 0.5f, passDirection, out _, step + 0.5f, mask, QueryTriggerInteraction.Ignore);
        transform.position += passDirection * step;
        Face(passDirection);
        timer += step;
        if (wallAhead || timer >= 40f)
        {
            StartVanish();
        }
    }

    private void StartVanish()
    {
        state = State.Vanishing;
        timer = 0f;
    }

    private void UpdateFear()
    {
        float fade = state == State.Vanishing ? Mathf.Clamp01(1f - timer) : 1f;
        float close = 1f - Mathf.InverseLerp(catchRadius, 40f, Vector3.Distance(transform.position, PlayerPoint));
        threat = Mathf.SmoothStep(0f, 1f, close) * fade;
        if (state == State.Waiting)
        {
            threat = Mathf.Max(threat, (timer - 0.9f) / 0.6f);
        }

        model.localPosition = modelPosition + Random.insideUnitSphere * 0.08f * (0.5f + threat);
        if (glow != null)
        {
            glow.enabled = state != State.Vanishing && Random.value > 0.15f;
        }
        if (rumble != null)
        {
            rumble.volume = fade;
            rumble.pitch = 0.85f + currentSpeed / 90f;
        }
        if (hiss != null)
        {
            hiss.volume = threat;
        }

        foreach (KeyValuePair<Light, float> entry in lights)
        {
            if (entry.Key != null)
            {
                float near = 1f - Vector3.Distance(entry.Key.transform.position, transform.position) / 20f;
                bool off = near > 0f && Random.value < 0.15f + 0.6f * near;
                entry.Key.intensity = off ? entry.Value * Random.Range(0f, 0.2f) : entry.Value;
            }
        }

        noise.color = new Color(1f, 1f, 1f, threat * 0.85f * Random.Range(0.65f, 1f));
        noise.uvRect = new Rect(Random.value, Random.value, Screen.width / 768f, Screen.height / 768f);
        for (int i = 0; i < bars.Count; i++)
        {
            float y = Random.value;
            float roll = Random.value;
            Color color = roll < 0.45f ? Color.white : roll < 0.85f ? Color.black : Color.red;
            color.a = Random.Range(0.3f, 0.8f) * threat;
            bars[i].enabled = i < bars.Count * threat && Random.value < 0.7f;
            bars[i].color = color;
            bars[i].rectTransform.anchorMin = new Vector2(0f, y);
            bars[i].rectTransform.anchorMax = new Vector2(1f, y + Random.Range(0.005f, 0.06f));
        }
    }

    private void CreateScreenStatic()
    {
        if (noiseTexture == null)
        {
            noiseTexture = new Texture2D(256, 256, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32[] pixels = new Color32[256 * 256];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Random.Range(0, 256);
                pixels[i] = new Color32(v, v, v, (byte)Random.Range(120, 256));
            }
            noiseTexture.SetPixels32(pixels);
            noiseTexture.Apply();
        }

        screen = new GameObject("RushScreenStatic", typeof(Canvas));
        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;

        noise = CreateLayer<RawImage>();
        noise.texture = noiseTexture;
        for (int i = 0; i < 10; i++)
        {
            bars.Add(CreateLayer<Image>());
        }
    }

    private T CreateLayer<T>() where T : Graphic
    {
        RectTransform rect = new GameObject(typeof(T).Name, typeof(RectTransform), typeof(T)).GetComponent<RectTransform>();
        rect.SetParent(screen.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        T graphic = rect.GetComponent<T>();
        graphic.raycastTarget = false;
        graphic.color = Color.clear;
        return graphic;
    }

    private AudioSource CreateAudio(GameObject owner, AudioClip clip, float volume)
    {
        if (clip == null)
        {
            return null;
        }
        AudioSource source = owner.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.volume = volume;
        source.spatialBlend = owner == gameObject ? 1f : 0f;
        source.minDistance = 6f;
        source.maxDistance = 80f;
        source.dopplerLevel = 1.5f;
        source.Play();
        return source;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null && (role == Role.SpawnTrigger || role == Role.DespawnTrigger))
        {
            Gizmos.color = role == Role.SpawnTrigger ? new Color(1f, 0.2f, 0.2f, 0.35f) : new Color(0.2f, 0.6f, 1f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
#endif
}
