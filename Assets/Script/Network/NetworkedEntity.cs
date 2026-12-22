using UnityEngine;

public class NetworkedEntity : MonoBehaviour
{
    public uint vid;
    public ushort raceNum;

    private Vector3 _targetPosition;
    private Quaternion _targetRotation;
    private bool _hasRotation = false;

    // Animator component to trigger animations if present
    private Animator _animator;

    void Start()
    {
        _targetPosition = transform.position;
        _targetRotation = transform.rotation;
        _animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        // Smoothly interpolate position
        transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.deltaTime * 10f);

        // Smoothly interpolate rotation
        if (_hasRotation)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, _targetRotation, Time.deltaTime * 10f);
        }

        // Play run/idle animation if animator is available
        if (_animator != null)
        {
            float distance = Vector3.Distance(transform.position, _targetPosition);
            bool isMoving = distance > 0.1f;
            _animator.SetBool("IsMoving", isMoving);
        }
    }

    public void SetTargetPosition(float x, float z, float rotAngle)
    {
        float terrainY = 0f;
        if (GameNetworkManager.Instance != null)
        {
            terrainY = GameNetworkManager.Instance.GetTerrainHeightAt(new Vector3(x, transform.position.y, z));
        }
        else
        {
            terrainY = transform.position.y;
        }

        // Offset the height based on Animator presence (real model vs cylinder)
        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null)
        {
            float yOffset = 0f;
            if (raceNum < 8 && (raceNum % 4) != 0) // Ninja (1, 5), Sura (2, 6), Shaman (3, 7) pivots are at hip
            {
                yOffset = 0.95f;
            }
            _targetPosition = new Vector3(x, terrainY + yOffset, z);
        }
        else
        {
            // Cylinder placeholders have pivot at center, so offset by 1.5m
            _targetPosition = new Vector3(x, terrainY + 1.5f, z);
        }

        if (rotAngle >= 0f)
        {
            _targetRotation = Quaternion.Euler(0, rotAngle, 0);
            _hasRotation = true;
        }
    }
}
