using UnityEngine;

public class FloatingText : MonoBehaviour
{
    public Color targetColor;
    private float _duration = 1.0f;
    private float _timer = 0f;
    private TextMesh _textMesh;

    void Start()
    {
        _textMesh = GetComponent<TextMesh>();
    }

    void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            Destroy(gameObject);
            return;
        }

        // Float upwards
        transform.Translate(Vector3.up * Time.deltaTime * 1.5f, Space.World);

        // Face the camera (Billboard effect)
        if (Camera.main != null)
        {
            transform.LookAt(transform.position + Camera.main.transform.rotation * Vector3.forward,
                Camera.main.transform.rotation * Vector3.up);
        }

        // Fade out alpha
        if (_textMesh != null)
        {
            float alpha = Mathf.Lerp(1f, 0f, _timer / _duration);
            _textMesh.color = new Color(targetColor.r, targetColor.g, targetColor.b, alpha);
        }
    }
}
