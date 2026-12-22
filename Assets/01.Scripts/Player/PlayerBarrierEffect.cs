using UnityEngine;

public class PlayerBarrierEffect : MonoBehaviour
{
    [Header("모양")]
    [SerializeField, Range(3, 48)] private int _sideCount = 6;
    [SerializeField, Min(0.1f)] private float _radius = 0.9f;

    [Header("거리")]
    [SerializeField] private float _frontOffset = 0.35f;
    [SerializeField] private float _heightOffset = -0.4f;

    [Header("연출")]
    [SerializeField, Min(0.05f)] private float _duration = 0.5f;
    [SerializeField, Min(1f)] private float _rippleScale = 1.5f;
    [SerializeField] private Color _flashColor = Color.white;
    [SerializeField] private Color _barrierColor = new Color(0.35f, 0.75f, 1f, 1f);

    private static readonly float[] _ringRadiusArray = { 0f, 0.7f, 0.9f, 1f, 1.12f };
    private static readonly float[] _ringAlphaArray = { 0.08f, 0.18f, 0.55f, 1f, 0f };

    private Mesh _mesh;
    private Material _bodyMaterial;
    private Material _rippleMaterial;
    private Transform _body;
    private Transform _ripple;
    private Transform _facing;
    private Camera _camera;
    private float _elapsed;

    private void Awake()
    {
        _mesh = CreateMesh();
        _body = CreateLayer("Body", out _bodyMaterial);
        _ripple = CreateLayer("Ripple", out _rippleMaterial);

        PlayerStatus playerStatus = GetComponentInParent<PlayerStatus>();
        _facing = playerStatus != null ? playerStatus.transform : transform;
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
        Destroy(_bodyMaterial);
        Destroy(_rippleMaterial);
    }

    private void Refresh()
    {
        float progress = Mathf.Clamp01(_elapsed / _duration);
        float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.2f));
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, progress));
        float spread = 1f - (1f - progress) * (1f - progress);

        Quaternion rotation = _camera != null ? _camera.transform.rotation : _facing.rotation;
        Vector3 position = transform.position - rotation * Vector3.forward * _frontOffset;
        position += Vector3.up * _heightOffset;

        _body.SetPositionAndRotation(position, rotation);
        _body.localScale = Vector3.one * (_radius * Mathf.Lerp(0.75f, 1f, grow));

        _ripple.SetPositionAndRotation(position, rotation);
        _ripple.localScale = Vector3.one * (_radius * Mathf.Lerp(1f, _rippleScale, spread));

        Color bodyColor = Color.Lerp(_flashColor, _barrierColor, Mathf.Clamp01(progress / 0.3f));
        bodyColor.a *= fade;
        _bodyMaterial.color = bodyColor;

        Color rippleColor = _barrierColor;
        rippleColor.a *= 0.5f * (1f - spread);
        _rippleMaterial.color = rippleColor;
    }

    private Transform CreateLayer(string layerName, out Material material)
    {
        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(transform, false);
        layer.AddComponent<MeshFilter>().sharedMesh = _mesh;

        material = new Material(Shader.Find("Sprites/Default"));
        MeshRenderer meshRenderer = layer.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        return layer.transform;
    }

    private Mesh CreateMesh()
    {
        int ringCount = _ringRadiusArray.Length;
        Vector3[] vertexArray = new Vector3[ringCount * _sideCount];
        Color[] colorArray = new Color[vertexArray.Length];
        int[] triangleArray = new int[(ringCount - 1) * _sideCount * 6];
        int triangleIndex = 0;

        for (int ring = 0; ring < ringCount; ring++)
        {
            for (int side = 0; side < _sideCount; side++)
            {
                float angle = Mathf.PI * 0.5f + Mathf.PI * 2f * side / _sideCount;
                Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                int index = ring * _sideCount + side;
                vertexArray[index] = direction * _ringRadiusArray[ring];
                colorArray[index] = new Color(1f, 1f, 1f, _ringAlphaArray[ring]);

                if (ring == ringCount - 1)
                {
                    continue;
                }

                int next = ring * _sideCount + (side + 1) % _sideCount;
                int outer = index + _sideCount;
                int outerNext = next + _sideCount;

                triangleArray[triangleIndex++] = index;
                triangleArray[triangleIndex++] = outer;
                triangleArray[triangleIndex++] = outerNext;
                triangleArray[triangleIndex++] = index;
                triangleArray[triangleIndex++] = outerNext;
                triangleArray[triangleIndex++] = next;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "PlayerBarrier";
        mesh.vertices = vertexArray;
        mesh.colors = colorArray;
        mesh.triangles = triangleArray;
        mesh.RecalculateBounds();
        return mesh;
    }
}
