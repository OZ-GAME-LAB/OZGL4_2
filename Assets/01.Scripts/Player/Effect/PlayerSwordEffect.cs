using UnityEngine;
using System.Collections.Generic;

public class PlayerSwordEffect : MonoBehaviour
{
    private const int CurveStepCount = 5;

    private struct TrailPoint
    {
        public Vector3 Inner;
        public Vector3 Tip;
        public float Time;
        public float Strength;
    }

    [Header("참조")]
    [SerializeField] private GameObject _sword; 
    [SerializeField] private Animator _animator;

    [Header("궤적")]
    [SerializeField, Min(0.05f)] private float _trailDuration = 0.18f;
    [SerializeField, Range(0f, 0.95f)] private float _trailInnerRatio = 0.45f;
    [SerializeField, Min(0f)] private float _minimumSpeed = 4f;
    [SerializeField, Min(0.1f)] private float _fullSpeed = 10f; 
    [SerializeField] private Color _trailColor = new Color(1f, 0.7f, 0.22f, 0.75f);
    [SerializeField] private Color _edgeColor = new Color(1f, 0.97f, 0.82f, 1f);

    [Header("명중")]
    [SerializeField, Min(0.05f)] private float _hitDuration = 0.25f;
    [SerializeField, Min(0.1f)] private float _hitSize = 0.9f;
    [SerializeField, Range(0, 20)] private int _sparkCount = 8;
    [SerializeField] private float _hitAngle = 35f;

    private readonly List<TrailPoint> _trailPointList = new List<TrailPoint>();
    private readonly List<Vector3> _vertexList = new List<Vector3>();
    private readonly List<Color> _colorList = new List<Color>();
    private readonly List<int> _triangleList = new List<int>();

    private GameObject _visual;
    private Mesh _mesh;
    private Material _material;
    private Transform _blade;
    private Vector3 _bladeBase;
    private Vector3 _bladeTip;
    private Vector3 _previousTip;
    private Vector3 _hitPoint;
    private Vector3 _right;
    private Vector3 _up;
    private float _time;
    private float _hitElapsed;
    private bool _isSwinging;
    private bool _hasPreviousTip;
    private bool _isHitPlaying;

    private void Awake()
    {
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }

        CreateVisual();
    }

    private void OnDisable()
    {
        _isSwinging = false;
        _isHitPlaying = false;
        _trailPointList.Clear();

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

    public void StartSwing()
    {
        if (isActiveAndEnabled == false)
        {
            return;
        }

        _trailPointList.Clear();
        _hasPreviousTip = false;
        _isSwinging = TryFindBlade();
    }

    public void StopSwing()
    {
        _isSwinging = false;
    }

    public void PlayHit(Vector3 position)
    {
        if (isActiveAndEnabled == false)
        {
            return;
        }

        _hitPoint = position;
        _hitElapsed = 0f;
        _isHitPlaying = true;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;

        if (deltaTime <= 0f)
        {
            return;
        }

        _time += deltaTime;

        if (_isSwinging)
        {
            RecordTrail(deltaTime);
        }

        RemoveOldPoints();

        if (_isHitPlaying)
        {
            _hitElapsed += deltaTime;
            _isHitPlaying = _hitElapsed < _hitDuration;
        }

        bool isVisible = _trailPointList.Count > 1 || _isHitPlaying;

        if (_visual.activeSelf != isVisible)
        {
            _visual.SetActive(isVisible);
        }

        if (isVisible)
        {
            Draw();
        }
    }

    private void RecordTrail(float deltaTime)
    {
        if (_blade == null)
        {
            _isSwinging = false;
            return;
        }

        Vector3 basePoint = transform.InverseTransformPoint(_blade.TransformPoint(_bladeBase));
        Vector3 tipPoint = transform.InverseTransformPoint(_blade.TransformPoint(_bladeTip));
        float speed = _hasPreviousTip ? Vector3.Distance(_previousTip, tipPoint) / deltaTime : 0f;
        _previousTip = tipPoint;
        _hasPreviousTip = true;

        TrailPoint point = new TrailPoint();
        point.Inner = Vector3.Lerp(basePoint, tipPoint, _trailInnerRatio);
        point.Tip = tipPoint;
        point.Time = _time;
        point.Strength = Mathf.InverseLerp(_minimumSpeed, _fullSpeed, speed);
        _trailPointList.Add(point);
    }

    private void RemoveOldPoints()
    {
        int removeCount = 0;

        while (removeCount < _trailPointList.Count && _time - _trailPointList[removeCount].Time > _trailDuration)
        {
            removeCount++;
        }

        _trailPointList.RemoveRange(0, removeCount);
    }

    private void Draw()
    {
        Camera camera = Camera.main;
        _right = camera != null ? camera.transform.right : Vector3.right;
        _up = camera != null ? camera.transform.up : Vector3.up;

        _vertexList.Clear();
        _colorList.Clear();
        _triangleList.Clear();

        AddTrail();

        if (_isHitPlaying)
        {
            Vector3 center = _hitPoint;

            if (camera != null)
            {
                center -= camera.transform.forward * 0.2f;
            }

            AddHit(center, Mathf.Clamp01(_hitElapsed / _hitDuration));
        }

        _mesh.Clear();
        _mesh.SetVertices(_vertexList);
        _mesh.SetColors(_colorList);
        _mesh.SetTriangles(_triangleList, 0);
        _mesh.RecalculateBounds();
    }

    private void AddTrail()
    {
        if (_trailPointList.Count < 2)
        {
            return;
        }

        int start = _vertexList.Count;
        int rowCount = 0;

        for (int i = 0; i < _trailPointList.Count - 1; i++)
        {
            TrailPoint before = _trailPointList[Mathf.Max(i - 1, 0)];
            TrailPoint from = _trailPointList[i];
            TrailPoint to = _trailPointList[i + 1];
            TrailPoint after = _trailPointList[Mathf.Min(i + 2, _trailPointList.Count - 1)];
            int stepCount = i == _trailPointList.Count - 2 ? CurveStepCount + 1 : CurveStepCount;

            for (int step = 0; step < stepCount; step++)
            {
                float ratio = (float)step / CurveStepCount;
                Vector3 inner = GetCurvePoint(before.Inner, from.Inner, to.Inner, after.Inner, ratio);
                Vector3 tip = GetCurvePoint(before.Tip, from.Tip, to.Tip, after.Tip, ratio);
                float age = _time - Mathf.Lerp(from.Time, to.Time, ratio);
                float fade = Mathf.Clamp01(1f - age / _trailDuration);
                float alpha = fade * Mathf.Lerp(from.Strength, to.Strength, ratio);
                AddTrailRow(transform.TransformPoint(inner), transform.TransformPoint(tip), alpha);
                rowCount++;
            }
        }

        for (int row = 0; row < rowCount - 1; row++)
        {
            int index = start + row * 3;
            AddQuad(index, index + 1, index + 4, index + 3);
            AddQuad(index + 1, index + 2, index + 5, index + 4);
        }
    }

    private void AddTrailRow(Vector3 inner, Vector3 tip, float alpha)
    {
        AddVertex(inner, _trailColor, 0f);
        AddVertex(Vector3.Lerp(inner, tip, 0.8f), _trailColor, alpha);
        AddVertex(tip, _edgeColor, alpha);
    }

    private void AddHit(Vector3 center, float progress)
    {
        float spread = 1f - (1f - progress) * (1f - progress);
        float alpha = 1f - progress;
        float radian = _hitAngle * Mathf.Deg2Rad;
        Vector3 direction = _right * Mathf.Cos(radian) + _up * Mathf.Sin(radian);
        Vector3 side = _up * Mathf.Cos(radian) - _right * Mathf.Sin(radian);
        float length = _hitSize * Mathf.Lerp(0.5f, 1f, spread);

        // 길고 뾰족한 베인 자국. 점점 얇아짐
        AddDiamond(center, direction * length, side * (0.2f * alpha), _trailColor, alpha, 0f);
        AddDiamond(center, direction * (length * 0.9f), side * (0.06f * alpha), _edgeColor, alpha, alpha);

        for (int i = 0; i < _sparkCount; i++)
        {
            float angle = Mathf.PI * 2f * i / _sparkCount + GetRandom(i, 1) * 0.7f;
            Vector3 sparkDirection = _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);
            Vector3 sparkSide = _up * Mathf.Cos(angle) - _right * Mathf.Sin(angle);
            float distance = _hitSize * Mathf.Lerp(0.35f, 0.85f, GetRandom(i, 2)) * spread;
            Vector3 point = center + sparkDirection * distance;
            AddDiamond(point, sparkDirection * (0.13f * alpha), sparkSide * 0.022f, _edgeColor, alpha, alpha * 0.5f);
        }
    }

    private void AddDiamond(Vector3 center, Vector3 length, Vector3 width, Color color, float centerAlpha, float edgeAlpha)
    {
        int start = _vertexList.Count;
        AddVertex(center, color, centerAlpha);
        AddVertex(center + length, color, edgeAlpha);
        AddVertex(center + width, color, edgeAlpha);
        AddVertex(center - length, color, edgeAlpha);
        AddVertex(center - width, color, edgeAlpha);

        for (int i = 0; i < 4; i++)
        {
            AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 4);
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

    private bool TryFindBlade()
    {
        _blade = null;

        if (_sword == null)
        {
            Debug.LogWarning("PlayerSwordEffect 의 Sword 칸이 비어 있습니다.", this);
            return false;
        }

        Renderer bladeRenderer = FindBladeRenderer();

        if (bladeRenderer == null)
        {
            Debug.LogWarning("검 모델에서 Renderer 를 찾지 못했습니다.", this);
            return false;
        }

        _blade = bladeRenderer.transform;

        if (bladeRenderer is SkinnedMeshRenderer skinnedRenderer && skinnedRenderer.rootBone != null)
        {
            _blade = skinnedRenderer.rootBone;
        }

        Bounds bounds = bladeRenderer.localBounds;
        Vector3 axis = GetLongestAxis(bounds.extents);
        Vector3 firstEnd = bounds.center - axis;
        Vector3 secondEnd = bounds.center + axis;
        Vector3 handPoint = GetHandPoint();
        float firstDistance = (_blade.TransformPoint(firstEnd) - handPoint).sqrMagnitude;
        float secondDistance = (_blade.TransformPoint(secondEnd) - handPoint).sqrMagnitude;
        bool isSecondTip = secondDistance >= firstDistance;
        _bladeBase = isSecondTip ? firstEnd : secondEnd;
        _bladeTip = isSecondTip ? secondEnd : firstEnd;
        return true;
    }

    private Renderer FindBladeRenderer()
    {
        Renderer largest = null;
        float largestSize = 0f;

        foreach (Renderer candidate in _sword.GetComponentsInChildren<Renderer>())
        {
            if (candidate is MeshRenderer == false && candidate is SkinnedMeshRenderer == false)
            {
                continue;
            }

            float size = candidate.bounds.size.sqrMagnitude;

            if (size > largestSize)
            {
                largest = candidate;
                largestSize = size;
            }
        }

        return largest;
    }

    private Vector3 GetHandPoint()
    {
        Transform hand = _animator != null && _animator.isHuman
            ? _animator.GetBoneTransform(HumanBodyBones.RightHand)
            : null;
        return hand != null ? hand.position : _sword.transform.position;
    }

    private static Vector3 GetLongestAxis(Vector3 extents)
    {
        if (extents.x >= extents.y && extents.x >= extents.z)
        {
            return new Vector3(extents.x, 0f, 0f);
        }

        if (extents.y >= extents.z)
        {
            return new Vector3(0f, extents.y, 0f);
        }

        return new Vector3(0f, 0f, extents.z);
    }

    private static Vector3 GetCurvePoint(Vector3 before, Vector3 from, Vector3 to, Vector3 after, float ratio)
    {
        float square = ratio * ratio;
        float cube = square * ratio;
        return 0.5f * (2f * from
            + (to - before) * ratio
            + (2f * before - 5f * from + 4f * to - after) * square
            + (3f * from - before - 3f * to + after) * cube);
    }

    private static float GetRandom(int index, int salt)
    {
        return Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.55f, 1f);
    }

    private void CreateVisual()
    {
        _mesh = new Mesh();
        _mesh.name = "PlayerSwordEffect";
        _mesh.MarkDynamic();

        _visual = new GameObject("PlayerSwordVisual");
        _visual.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _material = new Material(Shader.Find("Sprites/Default"));
        MeshRenderer meshRenderer = _visual.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        _visual.SetActive(false);
    }
}
