using UnityEngine;

public class PlayerBarrierEffect : MonoBehaviour
{
    private const int SideCount = 36;
    private const int RingCount = 14;

    [Header("크기")]
    [SerializeField, Min(0.1f)] private float _radius = 1.1f;
    [SerializeField, Min(0.1f)] private float _height = 2.1f;

    [Header("연출")]
    [SerializeField, Min(0.05f)] private float _duration = 0.7f;
    [SerializeField] private Color _barrierColor = new Color(0.3f, 0.7f, 1f, 1f);
    [SerializeField] private Color _flashColor = Color.white;

    [Header("투명도")]
    [SerializeField, Range(0f, 1f)] private float _surfaceAlpha = 0.08f;
    [SerializeField, Range(0f, 1f)] private float _edgeAlpha = 0.7f;
    [SerializeField, Range(0f, 1f)] private float _groundLineAlpha = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _rippleAlpha = 0.8f;

    private Mesh _mesh;
    private Material _material;
    private Transform _dome;
    private Transform _owner;
    private Camera _camera;
    private float _elapsed;

    private Vector3[] _normalArray;
    private float[] _impactAngleArray;
    private float[] _groundLineArray;
    private Color[] _colorArray;

    private void Awake()
    {
        PlayerStatus playerStatus = GetComponentInParent<PlayerStatus>();
        _owner = playerStatus != null ? playerStatus.transform : transform;

        CreateMesh();
        CreateDome();
    }

    private void OnEnable()
    {
        _camera = Camera.main;
        _elapsed = 0f;
        Refresh();
    }

    private void LateUpdate()
    {
        _elapsed += Time.deltaTime;
        Refresh();
    }

    private void OnDestroy()
    {
        Destroy(_mesh);
        Destroy(_material);
    }

    private void Refresh()
    {
        float progress = Mathf.Clamp01(_elapsed / _duration);
        float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.15f));
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, progress));

        _dome.SetPositionAndRotation(_owner.position, _owner.rotation);
        _dome.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, grow);

        RefreshColor(progress, fade);
    }

    private void RefreshColor(float progress, float fade)
    {
        Vector3 viewDirection = _camera != null ? -_camera.transform.forward : Vector3.back;
        Vector3 localView = Quaternion.Inverse(_owner.rotation) * viewDirection;

        float spread = 1f - (1f - progress) * (1f - progress);
        float rippleAngle = spread * Mathf.PI * 1.1f;

        for (int i = 0; i < _colorArray.Length; i++)
        {
            float edge = 1f - Mathf.Abs(Vector3.Dot(_normalArray[i], localView));
            edge = edge * edge * edge;

            float distance = (_impactAngleArray[i] - rippleAngle) / 0.35f;
            float ripple = Mathf.Exp(-distance * distance) * (1f - progress);

            float alpha = _surfaceAlpha + edge * _edgeAlpha
                + _groundLineArray[i] * _groundLineAlpha + ripple * _rippleAlpha;

            Color color = Color.Lerp(_barrierColor, _flashColor, ripple);
            color.a = Mathf.Clamp01(alpha) * fade;
            _colorArray[i] = color;
        }

        _mesh.SetColors(_colorArray);
    }

    private void CreateDome()
    {
        GameObject dome = new GameObject("Dome");
        _dome = dome.transform;
        _dome.SetParent(transform, false);
        dome.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _material = new Material(Shader.Find("Sprites/Default"));
        MeshRenderer meshRenderer = dome.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    private void CreateMesh()
    {
        int vertexCount = (RingCount + 1) * SideCount;
        Vector3[] vertexArray = new Vector3[vertexCount];
        int[] triangleArray = new int[RingCount * SideCount * 6];
        int triangleIndex = 0;

        _normalArray = new Vector3[vertexCount];
        _impactAngleArray = new float[vertexCount];
        _groundLineArray = new float[vertexCount];
        _colorArray = new Color[vertexCount];

        Vector3 impactDirection = new Vector3(0f, 0.35f, 1f).normalized;

        for (int ring = 0; ring <= RingCount; ring++)
        {
            float ringRatio = (float)ring / RingCount;
            float pitch = ringRatio * Mathf.PI * 0.5f;

            for (int side = 0; side < SideCount; side++)
            {
                float yaw = Mathf.PI * 2f * side / SideCount;
                Vector3 direction = new Vector3(
                    Mathf.Cos(pitch) * Mathf.Sin(yaw),
                    Mathf.Sin(pitch),
                    Mathf.Cos(pitch) * Mathf.Cos(yaw));
                int index = ring * SideCount + side;

                vertexArray[index] = new Vector3(direction.x * _radius, direction.y * _height, direction.z * _radius);
                _normalArray[index] = new Vector3(direction.x / _radius, direction.y / _height, direction.z / _radius).normalized;
                _impactAngleArray[index] = Vector3.Angle(direction, impactDirection) * Mathf.Deg2Rad;
                _groundLineArray[index] = Mathf.Clamp01(1f - ringRatio / 0.12f);

                if (ring == RingCount)
                {
                    continue;
                }

                int next = ring * SideCount + (side + 1) % SideCount;
                int upper = index + SideCount;
                int upperNext = next + SideCount;

                triangleArray[triangleIndex++] = index;
                triangleArray[triangleIndex++] = upper;
                triangleArray[triangleIndex++] = upperNext;
                triangleArray[triangleIndex++] = index;
                triangleArray[triangleIndex++] = upperNext;
                triangleArray[triangleIndex++] = next;
            }
        }

        _mesh = new Mesh();
        _mesh.name = "PlayerBarrierDome";
        _mesh.MarkDynamic();
        _mesh.vertices = vertexArray;
        _mesh.triangles = triangleArray;
        _mesh.RecalculateBounds();
    }
}
