using UnityEngine;
using System.Collections.Generic;

// 12/26 전찬우 · 광전사 전용 투사체 처리 분리. AI 검토 시 사용자에게 공유.
// public class PlayerProjectileEffect : MonoBehaviour
public partial class PlayerProjectileEffect : MonoBehaviour
{
    private const int RingSideCount = 32;
    private const int TrailCount = 14;

    [SerializeField] private Animator _animator;

    [Header("활")]
    [SerializeField, Min(1f)] private float _arrowSpeed = 24f;
    [SerializeField, Min(0.1f)] private float _arrowLength = 0.9f;
    [SerializeField] private Color _arrowColor = new Color(1f, 0.72f, 0.2f, 1f);
    [SerializeField] private Color _arrowCoreColor = new Color(1f, 0.96f, 0.78f, 1f);

    [Header("마법")]
    [SerializeField, Min(1f)] private float _magicSpeed = 14f;
    [SerializeField, Min(0.05f)] private float _magicSize = 0.24f;
    [SerializeField] private Color _magicColor = new Color(0.55f, 0.35f, 1f, 1f);
    [SerializeField] private Color _magicCoreColor = new Color(0.82f, 0.95f, 1f, 1f);

    [Header("명중")]
    [SerializeField, Min(0.1f)] private float _burstDuration = 0.4f;
    [SerializeField, Min(0.1f)] private float _burstSize = 0.9f;
    [SerializeField, Range(4, 24)] private int _sparkCount = 12;

    [Header("손을 못 찾을 때 쏘는 높이")]
    [SerializeField] private float _fallbackHeight = 1.2f;

    private readonly List<Vector3> _vertexList = new List<Vector3>();
    private readonly List<Color> _colorList = new List<Color>();
    private readonly List<int> _triangleList = new List<int>();

    private GameObject _visual;
    private Mesh _mesh;
    private Material _material;
    private Camera _camera;
    private AttackStyle _style;
    private Vector3 _startPoint;
    private Vector3 _targetPoint;
    private Vector3 _direction;
    private Vector3 _right;
    private Vector3 _up;
    private Vector3 _forward;
    private float _flightDuration;
    private float _elapsed;
    private bool _isFlying;
    private bool _isBursting;

    public bool IsFlying => _isFlying;

    private void Awake()
    {
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }

        TryGetComponent(out _berserker);
        CreateVisual();
    }

    private void OnDisable()
    {
        _isFlying = false;
        _isBursting = false;

        if (_visual != null)
        {
            _visual.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        Destroy(_visual);
        Destroy(_mesh);
        Destroy(_material);
    }

    public void Launch(AttackStyle style, Vector3 targetPoint)
    {
        _style = style;
        _targetPoint = targetPoint;
        _startPoint = GetStartPoint(style);
        _camera = Camera.main;

        Vector3 path = _targetPoint - _startPoint;
        float distance = path.magnitude;
        _direction = distance > 0.01f ? path / distance : transform.forward;

        float speed = style == AttackStyle.Ranged ? _arrowSpeed : _magicSpeed;
        _flightDuration = Mathf.Clamp(distance / speed, 0.1f, 0.5f);
        if (_berserker) BeginGreatsword();
        _elapsed = 0f;
        _isFlying = true;
        _isBursting = false;
        _visual.SetActive(true);
    }

    private void Update()
    {
        if (_isFlying == false && _isBursting == false)
        {
            return;
        }

        _elapsed += Time.deltaTime;

        if (_isFlying && _elapsed >= _flightDuration)
        {
            _isFlying = false;
            _isBursting = true;
            _elapsed = 0f;
        }
        else if (_isBursting && _elapsed >= _burstDuration)
        {
            _isBursting = false;
            _visual.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (_isFlying == false && _isBursting == false)
        {
            return;
        }

        _right = _camera != null ? _camera.transform.right : Vector3.right;
        _up = _camera != null ? _camera.transform.up : Vector3.up;
        _forward = _camera != null ? _camera.transform.forward : Vector3.forward;

        _vertexList.Clear();
        _colorList.Clear();
        _triangleList.Clear();

        // if (_isFlying)
        if (_berserker)
        {
            GreatswordFlight();
        }
        else if (_isFlying)
        {
            float progress = Mathf.Clamp01(_elapsed / _flightDuration);
            AddLaunchFlash(progress);

            if (_style == AttackStyle.Ranged)
            {
                AddArrow(progress);
            }
            else
            {
                AddMagic(progress);
            }
        }
        else
        {
            AddBurst(Mathf.Clamp01(_elapsed / _burstDuration));
        }

        _mesh.Clear();
        _mesh.SetVertices(_vertexList);
        _mesh.SetColors(_colorList);
        _mesh.SetTriangles(_triangleList, 0);
        _mesh.RecalculateBounds();
    }

    private void AddLaunchFlash(float progress)
    {
        float alpha = Mathf.Clamp01(1f - progress * 2.5f);
        float size = Mathf.Lerp(0.2f, 0.55f, progress);
        AddGlow(_startPoint, size, GetMainColor(), alpha * 0.7f);
        AddRing(_startPoint, size, GetMainColor(), alpha);
    }

    private void AddArrow(float progress)
    {
        Vector3 head = Vector3.Lerp(_startPoint, _targetPoint, progress);
        float traveled = Vector3.Distance(_startPoint, head);
        Vector3 tail = head - _direction * Mathf.Min(_arrowLength, traveled);
        Vector3 trail = head - _direction * Mathf.Min(_arrowLength * 3.5f, traveled);

        AddStreak(trail, head, 0.13f, _arrowColor, 0f, 0.55f);
        AddStreak(tail, head, 0.035f, _arrowCoreColor, 0.7f, 1f);
        AddArrowHead(head);
        AddGlow(head, 0.28f, _arrowColor, 0.65f);

        Vector3 side = GetSide(_direction);
        Vector3 previous = tail;

        for (int i = 1; i <= TrailCount; i++)
        {
            float ratio = (float)i / TrailCount;
            Vector3 point = Vector3.Lerp(tail, trail, ratio);
            point += side * (Mathf.Sin(ratio * 11f - _elapsed * 45f) * 0.09f * ratio);
            AddStreak(point, previous, 0.022f, _arrowCoreColor, 1f - ratio, 1f - (ratio - 1f / TrailCount));
            previous = point;
        }
    }

    private void AddArrowHead(Vector3 head)
    {
        Vector3 side = GetSide(_direction) * 0.075f;
        int start = _vertexList.Count;
        AddVertex(head + _direction * 0.14f, _arrowCoreColor, 1f);
        AddVertex(head - _direction * 0.09f + side, _arrowColor, 1f);
        AddVertex(head - _direction * 0.03f, _arrowCoreColor, 1f);
        AddVertex(head - _direction * 0.09f - side, _arrowColor, 1f);
        AddQuad(start, start + 1, start + 2, start + 3);
    }

    private void AddMagic(float progress)
    {
        float travel = Mathf.Lerp(progress, progress * progress, 0.6f);
        Vector3 center = Vector3.Lerp(_startPoint, _targetPoint, travel);
        float traveled = Vector3.Distance(_startPoint, center);
        float pulse = 1f + Mathf.Sin(_elapsed * 30f) * 0.1f;

        AddStreak(center - _direction * Mathf.Min(1.6f, traveled), center, _magicSize * 0.8f, _magicColor, 0f, 0.6f);

        for (int i = 0; i < TrailCount; i++)
        {
            float ratio = (i + 1f) / TrailCount;
            float angle = ratio * 9f - _elapsed * 16f + (i % 2) * Mathf.PI;
            Vector3 offset = (_right * Mathf.Cos(angle) + _up * Mathf.Sin(angle)) * (_magicSize * 0.9f);
            Vector3 point = center - _direction * Mathf.Min(1.5f * ratio, traveled) + offset;
            AddStar(point, _magicSize * 0.4f * (1f - ratio * 0.6f), _magicCoreColor, 1f - ratio);
        }

        AddGlow(center, _magicSize * 2.4f * pulse, _magicColor, 0.75f);
        AddGlow(center, _magicSize * 1.2f * pulse, _magicCoreColor, 1f);
        AddRing(center, _magicSize * 1.5f * pulse, _magicCoreColor, 0.55f);
    }

    private void AddBurst(float progress)
    {
        float spread = 1f - (1f - progress) * (1f - progress);
        float alpha = 1f - progress;
        Color mainColor = GetMainColor();
        Color coreColor = _style == AttackStyle.Ranged ? _arrowCoreColor : _magicCoreColor;
        float size = _style == AttackStyle.Ranged ? _burstSize * 0.75f : _burstSize;

        AddGlow(_targetPoint, size * Mathf.Lerp(0.5f, 1f, spread), mainColor, alpha * 0.8f);
        AddGlow(_targetPoint, size * 0.4f, coreColor, Mathf.Clamp01(1f - progress * 2.5f));

        if (_style == AttackStyle.Magic)
        {
            AddRing(_targetPoint, size * Mathf.Lerp(0.2f, 1.1f, spread), mainColor, alpha);
            AddRing(_targetPoint, size * Mathf.Lerp(0.1f, 0.7f, spread), coreColor, alpha * 0.8f);
        }

        for (int i = 0; i < _sparkCount; i++)
        {
            float angle = Mathf.PI * 2f * i / _sparkCount + GetRandom(i, 1) * 0.5f;
            Vector3 direction = _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
            float distance = size * Mathf.Lerp(0.6f, 1.3f, GetRandom(i, 2)) * spread;
            Vector3 point = _targetPoint + direction * distance;

            if (_style == AttackStyle.Magic)
            {
                AddStar(point, 0.13f, coreColor, alpha);
            }
            else
            {
                AddStreak(point - direction * (0.3f * alpha), point, 0.035f, coreColor, 0f, alpha);
            }
        }
    }

    private void AddStreak(Vector3 from, Vector3 to, float width, Color color, float fromAlpha, float toAlpha)
    {
        Vector3 side = GetSide(to - from) * width;
        int start = _vertexList.Count;
        AddVertex(from - side, color, 0f);
        AddVertex(from, color, fromAlpha);
        AddVertex(from + side, color, 0f);
        AddVertex(to - side, color, 0f);
        AddVertex(to, color, toAlpha);
        AddVertex(to + side, color, 0f);
        AddQuad(start, start + 1, start + 4, start + 3);
        AddQuad(start + 1, start + 2, start + 5, start + 4);
    }

    private void AddGlow(Vector3 center, float radius, Color color, float alpha)
    {
        int start = _vertexList.Count;
        AddVertex(center, color, alpha);

        for (int side = 0; side <= RingSideCount; side++)
        {
            AddVertex(center + GetCircleDirection(side) * radius, color, 0f);

            if (side < RingSideCount)
            {
                AddTriangle(start, start + side + 1, start + side + 2);
            }
        }
    }

    private void AddRing(Vector3 center, float radius, Color color, float alpha)
    {
        int start = _vertexList.Count;

        for (int side = 0; side <= RingSideCount; side++)
        {
            Vector3 direction = GetCircleDirection(side);
            AddVertex(center + direction * (radius * 0.8f), color, 0f);
            AddVertex(center + direction * radius, color, alpha);
            AddVertex(center + direction * (radius * 1.08f), color, 0f);

            if (side < RingSideCount)
            {
                int index = start + side * 3;
                AddQuad(index, index + 1, index + 4, index + 3);
                AddQuad(index + 1, index + 2, index + 5, index + 4);
            }
        }
    }

    private void AddStar(Vector3 center, float size, Color color, float alpha)
    {
        int start = _vertexList.Count;
        AddVertex(center, color, alpha);

        for (int i = 0; i < 8; i++)
        {
            float angle = Mathf.PI * 0.25f * i;
            float radius = i % 2 == 0 ? size : size * 0.28f;
            Vector3 direction = _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
            AddVertex(center + direction * radius, color, alpha * 0.6f);
            AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 8);
        }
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

    private Vector3 GetCircleDirection(int side)
    {
        float angle = Mathf.PI * 2f * side / RingSideCount;
        return _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
    }

    private Vector3 GetSide(Vector3 direction)
    {
        Vector3 side = Vector3.Cross(direction, _forward);
        return side.sqrMagnitude > 0.000001f ? side.normalized : _right;
    }

    private Color GetMainColor()
    {
        return _style == AttackStyle.Ranged ? _arrowColor : _magicColor;
    }

    private Vector3 GetStartPoint(AttackStyle style)
    {
        if (_berserker && _berserker.blade) return _berserker.BladeTip;
        HumanBodyBones handBone = style == AttackStyle.Ranged ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
        Transform hand = _animator != null && _animator.isHuman ? _animator.GetBoneTransform(handBone) : null;
        return hand != null ? hand.position : transform.position + Vector3.up * _fallbackHeight;
    }

    private static float GetRandom(int index, int salt)
    {
        return Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.55f, 1f);
    }

    private void CreateVisual()
    {
        _mesh = new Mesh();
        _mesh.name = "PlayerProjectileEffect";
        _mesh.MarkDynamic();

        _visual = new GameObject("PlayerProjectileVisual");
        _visual.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _material = new Material(Shader.Find("Sprites/Default"));
        MeshRenderer meshRenderer = _visual.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        _visual.SetActive(false);
    }
}
