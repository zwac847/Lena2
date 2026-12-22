using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float rotateSpeed = 720f;
    public Transform camTransform;
    public uint currentTargetVID = 0;

    // Animator bileşenine erişmek için bir değişken
    private Animator playerAnimator;

    [Header("Network Sync")]
    private Vector3 _lastSentPosition;
    private float _lastSentRotation;
    private float _moveSendTimer = 0f;
    private bool _wasMoving = false;

    void Start()
    {
        if (camTransform == null)
        {
            if (Camera.main != null)
            {
                camTransform = Camera.main.transform;
            }
            else
            {
                Debug.LogError("Ana kamera bulunamadı!");
            }
        }

        // Karakterin uzerindeki Animator bilesenini al
        playerAnimator = GetComponentInChildren<Animator>();
        if (playerAnimator == null)
        {
            Debug.LogError("Karakterin uzerinde Animator bileseni bulunamadi!");
        }

        _lastSentPosition = transform.position;
        _lastSentRotation = transform.eulerAngles.y;
    }

    void Update()
    {
        // Lazy-load the Animator component if it was missing during Start
        if (playerAnimator == null)
        {
            playerAnimator = GetComponentInChildren<Animator>();
        }

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        Vector3 inputDirection = new Vector3(h, 0, v);

        // Karakterin hareket edip etmediğini kontrol et
        bool isMoving = inputDirection.magnitude > 0.1f;

        // Animator'daki IsMoving parametresini ayarla
        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsMoving", isMoving);
        }

        if (isMoving)
        {
            Vector3 camForward = camTransform.forward;
            Vector3 camRight = camTransform.right;

            camForward.y = 0;
            camRight.y = 0;

            Vector3 desiredMoveDirection = (camForward.normalized * v) + (camRight.normalized * h);

            Quaternion toRotation = Quaternion.LookRotation(desiredMoveDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, toRotation, rotateSpeed * Time.deltaTime);

            float currentSpeed = moveSpeed;
            if (GameNetworkManager.Instance != null)
            {
                currentSpeed = 3.8f * (GameNetworkManager.Instance.movingSpeedPoint / 100.0f);
            }
            transform.Translate(Vector3.forward * currentSpeed * Time.deltaTime);

            // Keep the player grounded on the terrain
            if (GameNetworkManager.Instance != null)
            {
                float terrainY = GameNetworkManager.Instance.GetTerrainHeightAt(transform.position);
                transform.position = new Vector3(transform.position.x, terrainY, transform.position.z);
            }

            // Periyodik hareket paketi gönderimi
            _moveSendTimer += Time.deltaTime;
            if (_moveSendTimer >= 0.1f || Vector3.Distance(transform.position, _lastSentPosition) > 0.5f || Mathf.Abs(transform.eulerAngles.y - _lastSentRotation) > 10.0f)
            {
                SendMovePacket(1); // FUNC_MOVE = 1
                _moveSendTimer = 0f;
            }
        }
        else
        {
            // Hareket yeni durduysa durma paketini gönder (FUNC_WAIT = 0)
            if (_wasMoving)
            {
                SendMovePacket(0); // FUNC_WAIT = 0
            }
            _moveSendTimer = 0f;
        }

        _wasMoving = isMoving;

        // Left mouse click to select target
        if (Input.GetMouseButtonDown(0))
        {
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                {
                    NetworkedEntity netEntity = hit.collider.GetComponent<NetworkedEntity>();
                    if (netEntity != null)
                    {
                        currentTargetVID = netEntity.vid;
                        Debug.Log($"[Combat] Targeted entity VID={currentTargetVID}");
                    }
                }
            }
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (playerAnimator != null)
            {
                playerAnimator.SetTrigger("Attack");
            }
            if (GameNetworkManager.Instance != null)
            {
                GameNetworkManager.Instance.SendAttack(0, currentTargetVID);
            }
        }
    }

    private void SendMovePacket(byte func)
    {
        if (GameNetworkManager.Instance == null) return;

        float yaw = transform.eulerAngles.y;
        byte bRot = (byte)(yaw / 5.0f);

        GameNetworkManager.Instance.SendMove(func, bRot, transform.position.x, transform.position.z);

        _lastSentPosition = transform.position;
        _lastSentRotation = yaw;
    }
}