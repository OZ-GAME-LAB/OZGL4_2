using UnityEngine;
using System;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "PlayerCharacterCatalog", menuName = "Player/Character Catalog")]
public class PlayerCharacterCatalog : ScriptableObject

{
    [SerializeField] private List<PlayerCharacterData> _characterList = new List<PlayerCharacterData>();

    private readonly HashSet<string> _unlockedIdSet = new HashSet<string>();

    public event Action<PlayerCharacterData> CharacterSelected;

    public int Count => _characterList.Count;
    public int SelectedIndex { get; private set; }
    public PlayerCharacterData Selected => GetCharacter(SelectedIndex);

    private void OnEnable()
    {
        SelectedIndex = 0;
        _unlockedIdSet.Clear();
    }

    public PlayerCharacterData GetCharacter(int index)
    {
        return _characterList[index];
    }

    public bool IsUnlocked(int index)
    {
        if (index < 0 || index >= _characterList.Count)
        {
            return false;
        }

        PlayerCharacterData character = _characterList[index];
        return character.IsUnlockedAtStart || _unlockedIdSet.Contains(character.CharacterId);
    }

    public bool SelectCharacter(int index)
    {
        if (IsUnlocked(index) == false)
        {
            return false;
        }

        SelectedIndex = index;
        OnCharacterSelected(_characterList[index]);
        return true;
    }

    public void UnlockCharacter(string characterId)
    {
        _unlockedIdSet.Add(characterId);
    }

    private void OnCharacterSelected(PlayerCharacterData character)
    {
        CharacterSelected?.Invoke(character);
    }
}
