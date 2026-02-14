using UnityEngine;

public class Ball : MonoBehaviour
{
    [SerializeField] float knockback = 10f;

    void OnCollisionEnter(Collision other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            Rigidbody rb = other.gameObject.GetComponent<Rigidbody>();

            if (rb == null) return;

            Vector3 dir = other.transform.position - transform.position;
            rb.AddForce(dir.normalized * knockback, ForceMode.Impulse);
        }
    }
}
