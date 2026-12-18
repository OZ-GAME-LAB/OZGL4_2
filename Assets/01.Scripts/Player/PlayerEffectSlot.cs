using UnityEngine;
using System;

[Serializable]
public class PlayerEffectSlot
{
    [SerializeField] private PlayerEffectType _type;
    [SerializeField] private GameObject _prefab;
    [SerializeField] private Transform _anchor; // 이펙트를 붙일 위치
    [SerializeField] private float _duration = 1.5f; // 켜 둘 시간

    public PlayerEffectType Type => _type;
    public GameObject Prefab => _prefab;
    public Transform Anchor => _anchor;
    public float Duration => _duration;
}

[Serializable]
public class PlayerStatusEffectSlot
{
    [SerializeField] private string _statusId;
    [SerializeField] private GameObject _loopPrefab;
    [SerializeField] private Transform _anchor; // 붙일 위치

    public string StatusId => _statusId;
    public GameObject LoopPrefab => _loopPrefab;
    public Transform Anchor => _anchor;
}