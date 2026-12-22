using UnityEngine;

public class CameraController : MonoBehaviour
{
    // Hedeflenen transform (genellikle karakter)
    public Transform target;
    // Kamera ile hedef arasindaki baslangic mesafesi
    private float distance;

    // Yakinlasma/uzaklasma hizi
    public float zoomSpeed = 10f;
    // Donme hizi
    public float rotationSpeed = 5f;
    // Minimum ve maksimum yakinlasma mesafesi
    public float minDistance = 2f;
    public float maxDistance = 15f;

    // Kameranin yatay ve dikey donus acilari
    private float xRotation = 0f;
    private float yRotation = 0f;

    // Karakterin pivot noktasini yukseltmek icin offset
    public Vector3 targetOffset = new Vector3(0, 1.5f, 0); // Karakterin boyuna gore ayarlanabilir

    // Kameranin minimum yuksekligi
    public float minCameraHeight = 1f;

    void Start()
    {
        if (target != null)
        {
            // Baslangicta hedef ile kamera arasindaki mesafeyi hesapla, offset'i de dahil et
            distance = Vector3.Distance(transform.position, target.position + targetOffset);
        }

        // Baslangic donus acilarini kameranin mevcut rotasyonundan al
        Vector3 eulerAngles = transform.eulerAngles;
        xRotation = eulerAngles.y;
        yRotation = eulerAngles.x;

        // Kameranin pozisyonunu hemen guncelle
        UpdateCameraPosition();
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            distance = Vector3.Distance(transform.position, target.position + targetOffset);
            if (distance < minDistance) distance = 5f; // Eger mesafe cok yakinsa varsayilan guvenli mesafeye ayarla
        }
    }

    void Update()
    {
        // Mouse tekerlegi ile yakinlasma/uzaklasma
        Zoom();

        // Sag tik basiliyken kamera dondurme
        RotateCamera();

        // Kameranin yeni pozisyonunu guncelle
        UpdateCameraPosition();
    }

    private void Zoom()
    {
        float scrollInput = Input.GetAxis("Mouse ScrollWheel");
        distance -= scrollInput * zoomSpeed;
        distance = Mathf.Clamp(distance, minDistance, maxDistance);
    }

    private void RotateCamera()
    {
        if (Input.GetMouseButton(1))
        {
            xRotation += Input.GetAxis("Mouse X") * rotationSpeed;
            yRotation -= Input.GetAxis("Mouse Y") * rotationSpeed;
            yRotation = Mathf.Clamp(yRotation, -60f, 80f); // Dikey donus sinirlari
        }
    }

    private void UpdateCameraPosition()
    {
        if (target == null)
            return;

        // Donusleri Quaternion'a donustur
        Quaternion rotation = Quaternion.Euler(yRotation, xRotation, 0);

        // Hedefin pozisyonunu offset ile ayarla (karakterin goz hizasina getirmek icin)
        Vector3 targetPosition = target.position + targetOffset;

        // Kameranin hedefe gore yeni pozisyonunu hesapla
        Vector3 newPosition = targetPosition - rotation * Vector3.forward * distance;

        // Kamera yuksekligini kontrol et
        if (newPosition.y < minCameraHeight)
        {
            newPosition.y = minCameraHeight;
        }

        // Kameranin pozisyonunu ve rotasyonunu guncelle
        transform.position = newPosition;
        transform.rotation = rotation;
    }
}
