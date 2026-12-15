using UnityEngine;
using UnityEngine.Serialization;

public class SimpleDie : MonoBehaviour
{
    [SerializeField]
    [FormerlySerializedAs("particles")]
    private ParticleSystem deathParticles;
    [SerializeField]
    private Health health;
    [SerializeField]
    private DieBehaviour dieAction;

    private void Awake()
    {
        if (health == null)
        {
            health = GetComponent<Health>();
        }

        if (health != null)
        {
            health.OnDie += Die;
        }
    }

    private void ActivateDeathAction(Health deadObject)
    {
        if (!LanGameState.CanSimulate)
        {
            return;
        }

        if (dieAction == null)
        {
            dieAction = GetComponent<DieBehaviour>();
        }

        if (dieAction == null || !dieAction.isActiveAndEnabled)
        {
            return;
        }

        if (deadObject.TryGetComponent(out TilesMovement movement) && movement.Grid != null)
        {
            dieAction.Activate(movement.Coordinates);
            return;
        }

        TilesController grid = FindFirstObjectByType<TilesController>();
        if (grid != null)
        {
            dieAction.Activate(grid.PositionToCordinats(deadObject.transform.position));
        }
    }

    private void Die(Health deadObject)
    {
        try
        {
            ActivateDeathAction(deadObject);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (deathParticles != null)
        {
            ParticleSystem deathEffect = Instantiate(deathParticles, transform.position, transform.rotation);
            foreach (Component component in deathEffect.GetComponentsInChildren<Component>(true))
            {
                if (component is Transform || component is ParticleSystem || component is ParticleSystemRenderer)
                {
                    continue;
                }

                if (component is Behaviour behaviour)
                {
                    behaviour.enabled = false;
                }

                if (component is Renderer renderer)
                {
                    renderer.enabled = false;
                }

                if (component is Collider2D collider)
                {
                    collider.enabled = false;
                }

                Destroy(component);
            }

            deathEffect.Play();
            Destroy(deathEffect.gameObject, 5f);
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDie -= Die;
        }
    }
}
