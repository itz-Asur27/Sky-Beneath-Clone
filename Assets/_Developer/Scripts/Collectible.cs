using UnityEngine;

public class Collectible : MonoBehaviour
{
    public bool IsCollected { get; private set; }

    private Vector3 startPosition;
    private Quaternion startRotation;

    private void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsCollected) return;

        if (other.CompareTag("Player"))
        {
            GameManager.Instance.CollectItem(this);
        }
    }

    public void Collect()
    {
        IsCollected = true;
        gameObject.SetActive(false);
    }

    public void ResetCollectible()
    {
        IsCollected = false;
        transform.position = startPosition;
        transform.rotation = startRotation;
        gameObject.SetActive(true);
    }
}
