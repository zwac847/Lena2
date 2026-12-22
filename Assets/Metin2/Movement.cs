using UnityEngine;
using UnityEngine.EventSystems;

public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float rotateSpeed = 720f;
    public Transform camTransform;
    public uint currentTargetVID = 0;

    private Animator playerAnimator;

    [Header("Network Sync")]
    private Vector3 _lastSentPosition;
    private float _lastSentRotation;
    private float _moveSendTimer = 0f;
    private bool _wasMoving = false;
    private float _autoSaveTimer = 0f;

    void Start()
    {
        if (camTransform == null && Camera.main != null)
        {
            camTransform = Camera.main.transform;
        }

        playerAnimator = GetComponentInChildren<Animator>();
        _lastSentPosition = transform.position;
        _lastSentRotation = transform.eulerAngles.y;
    }

    void Update()
    {
        if (camTransform == null && Camera.main != null)
        {
            camTransform = Camera.main.transform;
        }

        if (playerAnimator == null)
        {
            playerAnimator = GetComponentInChildren<Animator>();
        }

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        // Combine keyboard input with Mobile Virtual Joystick input
        Vector2 mobileMove = MobileControlsHUD.MoveInput;
        if (mobileMove.sqrMagnitude > 0.01f)
        {
            h = mobileMove.x;
            v = mobileMove.y;
        }

        Vector3 inputDirection = new Vector3(h, 0f, v);
        bool isMoving = inputDirection.magnitude > 0.1f && !GMPanelUI.IsAnyModalOpen && !MobileControlsHUD.IsEditingHud;

        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsMoving", isMoving);
        }

        if (isMoving && camTransform != null)
        {
            Vector3 camForward = camTransform.forward;
            Vector3 camRight = camTransform.right;
            camForward.y = 0f;
            camRight.y = 0f;

            Vector3 desiredMoveDirection = (camForward.normalized * v) + (camRight.normalized * h);
            if (desiredMoveDirection.sqrMagnitude > 0.001f)
            {
                Quaternion toRotation = Quaternion.LookRotation(desiredMoveDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, toRotation, rotateSpeed * Time.deltaTime);
            }

            float currentSpeed = moveSpeed;
            if (GameNetworkManager.Instance != null)
            {
                currentSpeed = 3.8f * (GameNetworkManager.Instance.movingSpeedPoint / 100.0f);
            }

            float moveFactor = Mathf.Clamp01(inputDirection.magnitude);
            transform.Translate(Vector3.forward * currentSpeed * moveFactor * Time.deltaTime);

            if (GameNetworkManager.Instance != null)
            {
                float terrainY = GameNetworkManager.Instance.GetTerrainHeightAt(transform.position);
                transform.position = new Vector3(transform.position.x, terrainY, transform.position.z);
            }

            _moveSendTimer += Time.deltaTime;
            if (_moveSendTimer >= 0.08f || Vector3.Distance(transform.position, _lastSentPosition) > 0.4f || Mathf.Abs(transform.eulerAngles.y - _lastSentRotation) > 10.0f)
            {
                SendMovePacket(1); // FUNC_MOVE = 1
                _moveSendTimer = 0f;
            }
        }
        else
        {
            if (_wasMoving)
            {
                SendMovePacket(0); // FUNC_WAIT = 0
            }
            _moveSendTimer = 0f;
        }

        _wasMoving = isMoving;

        // Periodic local position auto-save (every 5 seconds)
        if (GameNetworkManager.Instance != null && GameNetworkManager.Instance.IsLocalOrLanMode)
        {
            _autoSaveTimer += Time.deltaTime;
            if (_autoSaveTimer >= 5f)
            {
                _autoSaveTimer = 0f;
                LocalSaveManager.UpdatePosition(GameNetworkManager.Instance.ActiveLocalSlot, transform.position);
            }
        }

        // Left mouse click / tap on world to select target (ignore UI clicks)
        if (Input.GetMouseButtonDown(0) && !MobileControlsHUD.IsEditingHud && !GMPanelUI.IsAnyModalOpen)
        {
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!overUi && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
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

        if (Input.GetKeyDown(KeyCode.Space) && !GMPanelUI.IsAnyModalOpen)
        {
            TriggerAttack();
        }
    }

    public void TriggerAttack()
    {
        if (playerAnimator != null)
        {
            playerAnimator.SetTrigger("Attack");
        }

        if (LanWorldHostClient.Instance != null && LanWorldHostClient.Instance.IsRunning)
        {
            LanWorldHostClient.Instance.SendLocalAttack(currentTargetVID);
        }
        else if (GameNetworkManager.Instance != null)
        {
            GameNetworkManager.Instance.SendAttack(0, currentTargetVID);
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && GameNetworkManager.Instance != null && GameNetworkManager.Instance.IsLocalOrLanMode)
        {
            LocalSaveManager.UpdatePosition(GameNetworkManager.Instance.ActiveLocalSlot, transform.position);
        }
    }

    private void OnDestroy()
    {
        if (GameNetworkManager.Instance != null && GameNetworkManager.Instance.IsLocalOrLanMode)
        {
            LocalSaveManager.UpdatePosition(GameNetworkManager.Instance.ActiveLocalSlot, transform.position);
        }
    }

    private void SendMovePacket(byte func)
    {
        float yaw = transform.eulerAngles.y;

        if (LanWorldHostClient.Instance != null && LanWorldHostClient.Instance.IsRunning)
        {
            LanWorldHostClient.Instance.SendLocalMove(transform.position.x, transform.position.z, yaw);
        }
        else if (GameNetworkManager.Instance != null)
        {
            byte bRot = (byte)(yaw / 5.0f);
            GameNetworkManager.Instance.SendMove(func, bRot, transform.position.x, transform.position.z);
        }

        _lastSentPosition = transform.position;
        _lastSentRotation = yaw;
    }
}
