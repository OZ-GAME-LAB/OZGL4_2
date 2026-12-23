using UnityEngine;
using System.Collections.Generic;

public enum ReactionEffectStyle
{
    Damaged,
    BlockGained
}

public class PlayerReactionEffect : MonoBehaviour
{
    private const int CircleSideCount = 32;
    private const int EdgeStepCount = 6;

    private static readonly Vector2[] ShieldPoints =
    {
        new Vector2(0f, 1f),
        new Vector2(0.75f, 0.8f),
        new Vector2(0.75f, 0.05f),
        new Vector2(0.5f, -0.5f),
        new Vector2(0f, -1f),
        new Vector2(-0.5f, -0.5f),
        new Vector2(-0.75f, 0.05f),
        new Vector2(-0.75f, 0.8f)
    };

    [SerializeField] private ReactionEffectStyle _style;

    [Header("연출")]
    [SerializeField, Min(0.1f)] private float _duration = 0.45f;
    [SerializeField, Min(0.1f)] private float _size = 0.8f;
    [SerializeField] private float _centerHeight = 1.1f;

    [Header("맞았을 때")]
    [SerializeField, Range(0, 24)] private int _shardCount = 12;
    [SerializeField, Min(0f)] private float _cameraOffset = 0.45f;

    [Header("방어를 얻을 때")]
    [SerializeField, Min(0f)] private float _forwardOffset = 0.6f;

    [Header("색")]
    [SerializeField] private Color _mainColor = new Color(1f, 0.16f, 0.12f, 1f);
    [SerializeField] private Color _coreColor = new Color(1f, 0.85f, 0.7f, 1f);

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

        _vertexList.Clear();
        _colorList.Clear();
        _triangleList.Clear();

        if (_style == ReactionEffectStyle.Damaged)
        {
            PlaceDamaged();
            AddDamaged(progress);
        }
        else
        {
            PlaceBlock();
            AddBlock(progress);
        }

        _mesh.Clear();
        _mesh.SetVertices(_vertexList);
        _mesh.SetColors(_colorList);
        _mesh.SetTriangles(_triangleList, 0);
        _mesh.RecalculateBounds();
    }

    private void PlaceDamaged()
    {
        Vector3 center = _owner.position + Vector3.up * _centerHeight;
        _right = Vector3.right;
        _up = Vector3.up;

        if (_camera != null)
        {
            _right = _camera.transform.right;
            _up = _camera.transform.up;
            center -= _camera.transform.forward * _cameraOffset;
        }

        _visual.SetPositionAndRotation(center, Quaternion.identity);
    }

    private void PlaceBlock()
    {
        Vector3 center = _owner.position + Vector3.up * _centerHeight + _owner.forward * _forwardOffset;
        _right = _owner.right;
        _up = Vector3.up;
        _visual.SetPositionAndRotation(center, Quaternion.identity);
    }

    private void AddDamaged(float progress)
    {
        float spread = 1f - (1f - progress) * (1f - progress);
        float alpha = 1f - progress;
        float flash = Mathf.Clamp01(1f - progress * 3f);

        AddGlow(Vector3.zero, _size * Mathf.Lerp(0.6f, 1.1f, spread), _mainColor, alpha * 0.7f);
        AddGlow(Vector3.zero, _size * 0.5f, _coreColor, flash);
        AddRing(_size * Mathf.Lerp(0.2f, 1f, spread), _mainColor, alpha * 0.8f);

        for (int i = 0; i < _shardCount; i++)
        {
            float angle = Mathf.PI * 2f * i / _shardCount + GetRandom(i, 1) * 0.5f;
            Vector3 direction = _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
            Vector3 side = _up * Mathf.Cos(angle) - _right * Mathf.Sin(angle);

            float spikeLength = _size * Mathf.Lerp(0.5f, 1.1f, GetRandom(i, 2));
            AddDiamond(direction * (spikeLength * 0.5f), direction * (spikeLength * 0.5f), side * 0.05f, _coreColor, flash);

            float distance = _size * Mathf.Lerp(0.5f, 1.2f, GetRandom(i, 3)) * spread;
            Vector3 point = direction * distance + Vector3.down * (0.5f * progress * progress);
            AddDiamond(point, direction * (0.09f * alpha), side * (0.04f * alpha), _mainColor, alpha);
        }
    }

    private void AddBlock(float progress)
    {
        float appear = Mathf.Clamp01(progress / 0.25f);
        float scale = _size * Mathf.Lerp(1.35f, 1f, 1f - (1f - appear) * (1f - appear));
        float alpha = appear * Mathf.Clamp01((1f - progress) / 0.4f);
        float sweep = Mathf.Lerp(-1.4f, 1.6f, Mathf.InverseLerp(0.15f, 0.75f, progress));

        AddShieldFill(scale, alpha, sweep);
        AddShieldBand(scale, 0.86f, 0.95f, 1f, alpha, sweep);
        AddShieldBand(scale, 1f, 1f, 1.14f, alpha * 0.45f, sweep);
        AddShieldBand(scale * 0.62f, 0.9f, 0.95f, 1f, alpha * 0.7f, sweep);

        float starSize = scale * 0.3f;
        AddDiamond(Vector3.zero, _up * starSize, _right * (starSize * 0.22f), _coreColor, alpha);
        AddDiamond(Vector3.zero, _right * starSize, _up * (starSize * 0.22f), _coreColor, alpha);
    }

    private void AddShieldFill(float scale, float alpha, float sweep)
    {
        int start = _vertexList.Count;
        int pointCount = ShieldPoints.Length * EdgeStepCount;
        AddVertex(Vector3.zero, _mainColor, alpha * 0.12f);

        for (int i = 0; i < pointCount; i++)
        {
            Vector2 point = GetShieldPoint(i);
            float shine = GetShine(point.y, sweep);
            AddVertex(GetPlanePoint(point * scale), _mainColor, alpha * (0.3f + shine * 0.4f));
            AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % pointCount);
        }
    }

    private void AddShieldBand(float scale, float inner, float middle, float outer, float alpha, float sweep)
    {
        int start = _vertexList.Count;
        int pointCount = ShieldPoints.Length * EdgeStepCount;

        for (int i = 0; i < pointCount; i++)
        {
            Vector2 point = GetShieldPoint(i);
            Color color = Color.Lerp(_mainColor, _coreColor, GetShine(point.y, sweep));
            AddVertex(GetPlanePoint(point * (scale * inner)), color, 0f);
            AddVertex(GetPlanePoint(point * (scale * middle)), color, alpha);
            AddVertex(GetPlanePoint(point * (scale * outer)), color, 0f);

            int index = start + i * 3;
            int next = start + (i + 1) % pointCount * 3;
            AddQuad(index, index + 1, next + 1, next);
            AddQuad(index + 1, index + 2, next + 2, next + 1);
        }
    }

    private void AddGlow(Vector3 center, float radius, Color color, float alpha)
    {
        int start = _vertexList.Count;
        AddVertex(center, color, alpha);

        for (int side = 0; side < CircleSideCount; side++)
        {
            AddVertex(center + GetCircleDirection(side) * radius, color, 0f);
            AddTriangle(start, start + 1 + side, start + 1 + (side + 1) % CircleSideCount);
        }
    }

    private void AddRing(float radius, Color color, float alpha)
    {
        int start = _vertexList.Count;

        for (int side = 0; side < CircleSideCount; side++)
        {
            Vector3 direction = GetCircleDirection(side);
            AddVertex(direction * (radius * 0.75f), color, 0f);
            AddVertex(direction * radius, color, alpha);
            AddVertex(direction * (radius * 1.08f), color, 0f);

            int index = start + side * 3;
            int next = start + (side + 1) % CircleSideCount * 3;
            AddQuad(index, index + 1, next + 1, next);
            AddQuad(index + 1, index + 2, next + 2, next + 1);
        }
    }

    private void AddDiamond(Vector3 center, Vector3 length, Vector3 width, Color color, float alpha)
    {
        int start = _vertexList.Count;
        AddVertex(center + length, color, alpha);
        AddVertex(center + width, color, alpha);
        AddVertex(center - length, color, alpha);
        AddVertex(center - width, color, alpha);
        AddQuad(start, start + 1, start + 2, start + 3);
    }

    private void AddVertex(Vector3 position, Color color, float alpha)
    {
        color.a *= alpha;
        _vertexList.Add(position);
        _colorList.Add(color);
    }

    private void AddTriangle(int first, int second, int third)
    {
        _triangleList.Add(first);
        _triangleList.Add(second);
        _triangleList.Add(third);
    }

    private void AddQuad(int first, int second, int third, int fourth)
    {
        AddTriangle(first, second, third);
        AddTriangle(first, third, fourth);
    }

    private Vector3 GetPlanePoint(Vector2 point)
    {
        return _right * point.x + _up * point.y;
    }

    private Vector3 GetCircleDirection(int side)
    {
        float angle = Mathf.PI * 2f * side / CircleSideCount;
        return _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
    }

    private static Vector2 GetShieldPoint(int index)
    {
        int corner = index / EdgeStepCount;
        float ratio = (float)(index % EdgeStepCount) / EdgeStepCount;
        return Vector2.Lerp(ShieldPoints[corner], ShieldPoints[(corner + 1) % ShieldPoints.Length], ratio);
    }

    private static float GetShine(float height, float sweep)
    {
        return Mathf.Clamp01(1f - Mathf.Abs(height - sweep) / 0.45f);
    }

    private static float GetRandom(int index, int salt)
    {
        return Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.55f, 1f);
    }

    private void CreateVisual()
    {
        _mesh = new Mesh();
        _mesh.name = "PlayerReactionEffect";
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
