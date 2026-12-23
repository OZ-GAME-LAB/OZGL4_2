using UnityEngine;
using System;
using System.Collections.Generic;

[Serializable]
public class PlayerModelSlot
{
    [SerializeField] private string _characterId;
    [SerializeField] private Avatar _avatar;
    [SerializeField] private List<GameObject> _partList = new List<GameObject>();
    [SerializeField] private List<Transform> _anchorList = new List<Transform>();

    public string CharacterId => _characterId;
    public Avatar Avatar => _avatar;
    public List<GameObject> PartList => _partList;

    public Transform FindAnchor(int index)
    {
        return index < _anchorList.Count ? _anchorList[index] : null;
    }
}

[RequireComponent(typeof(Animator))]
public class PlayerAppearance : MonoBehaviour
{
    [SerializeField] private PlayerCharacterCatalog _catalog;
    [SerializeField] private List<Transform> _socketList = new List<Transform>();
    [SerializeField] private List<PlayerModelSlot> _modelList = new List<PlayerModelSlot>();

    private readonly List<Transform> _homeParentList = new List<Transform>();
    private readonly List<Vector3> _homePositionList = new List<Vector3>();
    private readonly List<Quaternion> _homeRotationList = new List<Quaternion>();

    private Animator _animator;
    private Avatar _defaultAvatar;
    private string _currentId;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _defaultAvatar = _animator.avatar;

        foreach (Transform socket in _socketList)
        {
            _homeParentList.Add(socket.parent);
            _homePositionList.Add(socket.localPosition);
            _homeRotationList.Add(socket.localRotation);
        }
    }

    private void OnEnable()
    {
        if (_catalog == null)
        {
            Debug.LogWarning("PlayerAppearance 에 Catalog 를 넣어 주세요.", this);
            return;
        }

        _catalog.CharacterSelected += HandleCharacterSelected;
        Apply(_catalog.Selected);
    }

    private void OnDisable()
    {
        if (_catalog != null)
        {
            _catalog.CharacterSelected -= HandleCharacterSelected;
        }
    }

    private void HandleCharacterSelected(PlayerCharacterData character)
    {
        Apply(character);
    }

    private void Apply(PlayerCharacterData character)
    {
        if (_currentId == character.CharacterId)
        {
            return;
        }

        PlayerModelSlot target = _modelList.Find(slot => slot.CharacterId == character.CharacterId);

        if (target == null)
        {
            Debug.LogWarning(character.CharacterId + " 의 모델이 Model List 에 없습니다.", this);
            return;
        }

        _currentId = character.CharacterId;

        foreach (PlayerModelSlot slot in _modelList)
        {
            foreach (GameObject part in slot.PartList)
            {
                part.SetActive(slot == target);
            }
        }

        MoveSockets(target);

        _animator.avatar = target.Avatar != null ? target.Avatar : _defaultAvatar;
        _animator.Rebind();
    }

    private void MoveSockets(PlayerModelSlot target)
    {
        for (int i = 0; i < _socketList.Count; i++)
        {
            Transform anchor = target.FindAnchor(i);

            if (anchor != null)
            {
                _socketList[i].SetParent(anchor, false);
                _socketList[i].localPosition = Vector3.zero;
                _socketList[i].localRotation = Quaternion.identity;
            }
            else
            {
                _socketList[i].SetParent(_homeParentList[i], false);
                _socketList[i].localPosition = _homePositionList[i];
                _socketList[i].localRotation = _homeRotationList[i];
            }
        }
    }

#if UNITY_EDITOR
    [ContextMenu("테스트: 기본 캐릭터")]
    private void TestDefault()
    {
        _catalog.SelectCharacter(0);
    }

    [ContextMenu("테스트: 해금 캐릭터")]
    private void TestUnlock()
    {
        _catalog.UnlockCharacter("unlock");
        _catalog.SelectCharacter(1);
    }
#endif
}
