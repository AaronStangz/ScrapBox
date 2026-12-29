using UnityEngine;

// Put this on the object that breaks (on its prefab).
public class SpawnItemsOnBreak : MonoBehaviour
{
    [Tooltip("Items that can fall out. Leave empty to test with small cubes.")]
    [SerializeField] private GameObject[] itemPrefabs;
    [SerializeField] private int itemCount = 5;
    [SerializeField] private float scatterRadius = 0.2f;
    [SerializeField] private float scatterSpeed = 2f;

    public void SpawnItems()
    {
        for (int i = 0; i < itemCount; i++)
        {
            Vector3 position = transform.position + Random.insideUnitSphere * scatterRadius;
            GameObject item;

            if (itemPrefabs != null && itemPrefabs.Length > 0)
            {
                GameObject prefab = itemPrefabs[Random.Range(0, itemPrefabs.Length)];
                item = Instantiate(prefab, position, Random.rotation);
            }
            else
            {
                item = GameObject.CreatePrimitive(PrimitiveType.Cube);
                item.transform.SetPositionAndRotation(position, Random.rotation);
                item.transform.localScale = Vector3.one * 0.1f;
            }

            if (!item.TryGetComponent(out Rigidbody body))
                body = item.AddComponent<Rigidbody>();

            body.linearVelocity = Random.insideUnitSphere * scatterSpeed;
        }
    }
}