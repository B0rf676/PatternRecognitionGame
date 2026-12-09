using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuPlayLink : MonoBehaviour
{
    public AudioClip clickSound;
    private AudioSource audioSource;
    private bool loading;

    private void Awake()
    {
        BoxCollider2D collider = GetComponent<BoxCollider2D>();
        if (collider == null) collider = gameObject.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    private void OnMouseDown()
    {
        if (loading) return;
        loading = true;
        if (clickSound != null) audioSource.PlayOneShot(clickSound);
        StartCoroutine(Navigate());
    }

    private IEnumerator Navigate()
    {
        yield return new WaitForSecondsRealtime(0.12f);
        if (Application.CanStreamedLevelBeLoaded("PlaySelectionMenu")) SceneManager.LoadScene("PlaySelectionMenu");
        else { Debug.LogError("Add PlaySelectionMenu to the Build Profile Scene List."); loading = false; }
    }
}
