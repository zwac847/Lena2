using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target;
    private float distance = 7f;

    public float zoomSpeed = 10f;
    public float rotationSpeed = 5f;
    public float touchRotationSpeed = 0.28f;
    public float touchZoomSpeed = 0.02f;
    public float minDistance = 2f;
    public float maxDistance = 15f;

    private float xRotation = 0f;
    private float yRotation = 20f;

    public Vector3 targetOffset = new Vector3(0, 1.5f, 0);
    public float minCameraHeight = 1f;

    private int _cameraFingerId = -1;

    void Start()
    {
        if (target != null)
        {
            distance = Mathf.Clamp(Vector3.Distance(transform.position, target.position + targetOffset), minDistance, maxDistance);
        }
        else
        {
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        Vector3 eulerAngles = transform.eulerAngles;
        xRotation = eulerAngles.y;
        yRotation = Mathf.Clamp(eulerAngles.x > 180f ? eulerAngles.x - 360f : eulerAngles.x, -60f, 80f);

        UpdateCameraPosition();
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            float currentDist = Vector3.Distance(transform.position, target.position + targetOffset);
            distance = (currentDist < minDistance || currentDist > maxDistance) ? 7f : currentDist;
        }
    }

    void Update()
    {
        Zoom();
        RotateCamera();
        HandleTouchCamera();
        UpdateCameraPosition();
    }

    private void Zoom()
    {
        float scrollInput = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scrollInput) > 0.0001f)
        {
            distance -= scrollInput * zoomSpeed;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }
    }

    private void RotateCamera()
    {
        if (Input.GetMouseButton(1) && !MobileControlsHUD.IsEditingHud && !GMPanelUI.IsAnyModalOpen)
        {
            xRotation += Input.GetAxis("Mouse X") * rotationSpeed;
            yRotation -= Input.GetAxis("Mouse Y") * rotationSpeed;
            yRotation = Mathf.Clamp(yRotation, -60f, 80f);
        }
    }

    private void HandleTouchCamera()
    {
        if (Input.touchCount == 0 || MobileControlsHUD.IsEditingHud || GMPanelUI.IsAnyModalOpen)
        {
            _cameraFingerId = -1;
            return;
        }

        // Collect all touches that are NOT on UI / Joystick
        Touch? freeTouchA = null;
        Touch? freeTouchB = null;

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (MobileControlsHUD.IsPointerBlockingCamera(t.fingerId)) continue;

            if (!freeTouchA.HasValue) freeTouchA = t;
            else if (!freeTouchB.HasValue) freeTouchB = t;
        }

        // Two free fingers -> Pinch-to-zoom
        if (freeTouchA.HasValue && freeTouchB.HasValue)
        {
            _cameraFingerId = -1;
            Touch t0 = freeTouchA.Value;
            Touch t1 = freeTouchB.Value;

            Vector2 prevPos0 = t0.position - t0.deltaPosition;
            Vector2 prevPos1 = t1.position - t1.deltaPosition;

            float prevMag = (prevPos0 - prevPos1).magnitude;
            float currMag = (t0.position - t1.position).magnitude;
            float diff = currMag - prevMag;

            distance = Mathf.Clamp(distance - diff * touchZoomSpeed, minDistance, maxDistance);
            return;
        }

        // One free finger -> Orbit camera rotation
        if (freeTouchA.HasValue)
        {
            Touch t = freeTouchA.Value;
            if (t.phase == TouchPhase.Began)
            {
                _cameraFingerId = t.fingerId;
            }
            else if (t.phase == TouchPhase.Moved && (_cameraFingerId == -1 || _cameraFingerId == t.fingerId))
            {
                _cameraFingerId = t.fingerId;
                xRotation += t.deltaPosition.x * touchRotationSpeed;
                yRotation -= t.deltaPosition.y * touchRotationSpeed;
                yRotation = Mathf.Clamp(yRotation, -10f, 75f);
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (_cameraFingerId == t.fingerId) _cameraFingerId = -1;
            }
        }
        else
        {
            _cameraFingerId = -1;
        }
    }

    private void UpdateCameraPosition()
    {
        if (target == null)
            return;

        Quaternion rotation = Quaternion.Euler(yRotation, xRotation, 0);
        Vector3 targetPosition = target.position + targetOffset;
        Vector3 newPosition = targetPosition - rotation * Vector3.forward * distance;

        if (newPosition.y < minCameraHeight)
        {
            newPosition.y = minCameraHeight;
        }

        transform.position = newPosition;
        transform.rotation = rotation;
    }
}
