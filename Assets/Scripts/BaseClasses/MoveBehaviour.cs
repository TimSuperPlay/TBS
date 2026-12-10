using UnityEngine;

public abstract class MoveBehaviour : MonoBehaviour
{
    public abstract void Activate(GameObject target, Vector2Int position, float amount);
}
