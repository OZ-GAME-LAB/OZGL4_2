using UnityEngine;
using System.Collections.Generic;

public enum PotionEffectStyle
{
    Heal,
    Mana,
    Vigor
}

public class PlayerPotionEffect : MonoBehaviour
{
    private const int RingSideCount = 40;

    [SerializeField] private PotionEffectStyle _style;

    [Header("연출")]
    [SerializeField, Min(0.1f)] private float _duration = 1.1f;
    [SerializeField, Range(1, 40)] private int _particleCount = 16;
    [SerializeField, Min(0.1f)] private float _particleSize = 0.13f;

    [Header("크기")]
    [SerializeField, Min(0.1f)] private float _radius = 0.65f;
    [SerializeField, Min(0.1f)] private float _height = 1.9f;

    [Header("색")]
    [SerializeField] private Color _mainColor = new Color(0.3f, 1f, 0.45f, 1f);
    [SerializeField] private Color _coreColor = new Color(0.9f, 1f, 0.9f, 1f);

    private readonly List<Vector3> _vertexList = new List<Vector3>();
    private readonly List<Color> _colorList = new List<Color>();
    private readonly List<int> _triangleList = new List<int>();

    private Mesh _mesh;
    private Material _material;
    private Transform _visual;
    private Transform _owner;
    private Camera _camera;
    private Vector3 _right;
    private Vector3 _up;
    private float _elapsed;

    private void Awake()
    {
        PlayerStatus playerStatus = GetComponentInParent<PlayerStatus>();
        _owner = playerStatus != null ? playerStatus.transform : transform;
        CreateVisual();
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
        _visual.SetPositionAndRotation(_owner.position, Quaternion.identity);
        _right = _camera != null ? _camera.transform.right : Vector3.right;
        _up = _camera != null ? _camera.transform.up : Vector3.up;

        _vertexList.Clear();
        _colorList.Clear();
        _triangleList.Clear();

        AddGroundRing(progress);
        AddBodyGlow(progress);

        for (int i = 0; i < _particleCount; i++)
        {
            AddParticle(i, progress);
        }

        _mesh.Clear();
        _mesh.SetVertices(_vertexList);
        _mesh.SetColors(_colorList);
        _mesh.SetTriangles(_triangleList, 0);
    }

    private void AddParticle(int index, float progress)
    {
        // 입자마다 조금씩 늦게 출발
        float time = (progress - GetRandom(index, 1) * 0.45f) / 0.55f;

        if (time <= 0f || time >= 1f)
        {
            return;
        }

        float angle = Mathf.PI * 2f * index / _particleCount + GetRandom(index, 2) * 0.6f;
        float distance = _radius * Mathf.Lerp(0.6f, 1f, GetRandom(index, 3));
        float alpha = Mathf.Sin(time * Mathf.PI);
        float y;

        switch (_style)
        {
            case PotionEffectStyle.Mana:
                angle += time * 4f;
                distance = Mathf.Lerp(distance * 2f, 0.1f, time * time);
                y = Mathf.Lerp(GetRandom(index, 4) * _height, _height * 0.55f, time);
                break;
            case PotionEffectStyle.Vigor:
                y = Mathf.Lerp(0f, _height * 1.15f, time * time);
                break;
            default:
                angle += Mathf.Sin(time * 5f) * 0.15f;
                y = Mathf.Lerp(0.2f, _height, time);
                break;
        }

        Vector3 center = new Vector3(Mathf.Cos(angle) * distance, y, Mathf.Sin(angle) * distance);
        AddShape(center, alpha);
    }

    private void AddShape(Vector3 center, float alpha)
    {
        switch (_style)
        {
            case PotionEffectStyle.Mana:
                AddDiamond(center, _particleSize * 1.5f, _particleSize * 2.2f, _mainColor, alpha * 0.6f, 0f);
                AddDiamond(center, _particleSize * 0.55f, _particleSize, _coreColor, alpha, alpha * 0.7f);
                break;
            case PotionEffectStyle.Vigor:
                AddDiamond(center, _particleSize, _particleSize * 4f, _mainColor, alpha * 0.8f, 0f);
                AddDiamond(center, _particleSize * 0.35f, _particleSize * 2.4f, _coreColor, alpha, 0f);
                break;
            default:
                float length = _particleSize;
                float width = _particleSize * 0.34f;
                AddDiamond(center, length * 2f, length * 2f, _mainColor, alpha * 0.45f, 0f);
                AddBox(center, length, width, _mainColor, alpha);
                AddBox(center, width, length, _mainColor, alpha);
                AddBox(center, length * 0.7f, width * 0.4f, _coreColor, alpha);
                AddBox(center, width * 0.4f, length * 0.7f, _coreColor, alpha);
                break;
        }
    }

    private void AddGroundRing(float progress)
    {
        float spread = 1f - (1f - progress) * (1f - progress);
        float ringRadius = _style == PotionEffectStyle.Mana
            ? Mathf.Lerp(_radius * 2f, _radius * 0.4f, spread)
            : Mathf.Lerp(_radius * 0.4f, _radius * 1.8f, spread);
        float alpha = Mathf.Sin(progress * Mathf.PI) * 0.8f;
        int start = _vertexList.Count;

        for (int side = 0; side <= RingSideCount; side++)
        {
            float angle = Mathf.PI * 2f * side / RingSideCount;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 lift = Vector3.up * 0.06f;
            AddVertex(direction * (ringRadius * 0.7f) + lift, _mainColor, 0f);
            AddVertex(direction * ringRadius + lift, _mainColor, alpha);
            AddVertex(direction * (ringRadius * 1.12f) + lift, _mainColor, 0f);

            if (side == RingSideCount)
            {
                continue;
            }

            int index = start + side * 3;
            AddQuad(index, index + 1, index + 4, index + 3);
            AddQuad(index + 1, index + 2, index + 5, index + 4);
        }
    }

    private void AddBodyGlow(float progress)
    {
        float alpha = Mathf.Sin(progress * Mathf.PI) * 0.35f;
        AddDiamond(Vector3.up * (_height * 0.5f), _radius * 1.3f, _height * 0.75f, _mainColor, alpha, 0f);
    }

    private void AddDiamond(Vector3 center, float width, float height, Color color, float centerAlpha, float edgeAlpha)
    {
        int start = _vertexList.Count;
        AddVertex(center, color, centerAlpha);
        AddVertex(center + _up * height, color, edgeAlpha);
        AddVertex(center + _right * width, color, edgeAlpha);
        AddVertex(center - _up * height, color, edgeAlpha);
        AddVertex(center - _right * width, color, edgeAlpha);

        for (int i = 0; i < 4; i++)
        {
            _triangleList.Add(start);
            _triangleList.Add(start + 1 + i);
            _triangleList.Add(start + 1 + (i + 1) % 4);
        }
    }

    private void AddBox(Vector3 center, float width, float height, Color color, float alpha)
    {
        int start = _vertexList.Count;
        AddVertex(center - _right * width - _up * height, color, alpha);
        AddVertex(center - _right * width + _up * height, color, alpha);
        AddVertex(center + _right * width + _up * height, color, alpha);
        AddVertex(center + _right * width - _up * height, color, alpha);
        AddQuad(start, start + 1, start + 2, start + 3);
    }

    private void AddVertex(Vector3 position, Color color, float alpha)
    {
        color.a *= alpha;
        _vertexList.Add(position);
        _colorList.Add(color);
    }

    private void AddQuad(int first, int second, int third, int fourth)
    {
        _triangleList.Add(first);
        _triangleList.Add(second);
        _triangleList.Add(third);
        _triangleList.Add(first);
        _triangleList.Add(third);
        _triangleList.Add(fourth);
    }

    private static float GetRandom(int index, int salt)
    {
        return Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.55f, 1f);
    }

    private void CreateVisual()
    {
        _mesh = new Mesh();
        _mesh.name = "PlayerPotionEffect";
        _mesh.MarkDynamic();

        GameObject visual = new GameObject("Visual");
        _visual = visual.transform;
        _visual.SetParent(transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _material = new Material(Shader.Find("Sprites/Default"));
        MeshRenderer meshRenderer = visual.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }
}
