using System.Collections;
using UnityEngine;

public class PlayerAudioSystem : MonoBehaviour
{
    [Header("Collision Audio Settings")]
    [SerializeField] private AudioSource audioSource;
    public AudioClip[] collisionSoundClips;
    public float soundPlayInterval = 0.2f;
    public float soundPlayIntervalGround = 1f;

    private bool isPlayingCollisionSound;

    private void OnCollisionEnter(Collision collision)
    {
        if (isPlayingCollisionSound) return;
        if (collision.relativeVelocity.sqrMagnitude < 0.1f) return;

        int layer = collision.gameObject.layer;

        if (layer == LayerMask.NameToLayer("Player"))
        {
            StartCoroutine(PlayRandomCollisionSound(soundPlayInterval));
        }
        else if (layer == LayerMask.NameToLayer("Ground"))
        {
            StartCoroutine(PlayRandomCollisionSound(soundPlayIntervalGround));
        }
    }

    private IEnumerator PlayRandomCollisionSound(float interval)
    {
        isPlayingCollisionSound = true;

        if (collisionSoundClips != null && collisionSoundClips.Length > 0 && audioSource != null)
        {
            int randomIndex = Random.Range(0, collisionSoundClips.Length);
            audioSource.PlayOneShot(collisionSoundClips[randomIndex]);
        }

        yield return new WaitForSeconds(interval);
        isPlayingCollisionSound = false;
    }
}
