using UnityEngine;

[CreateAssetMenu(fileName = "PlayerCharacter", menuName = "Player/Character Data")]
public class PlayerCharacterData : ScriptableObject
{
    [SerializeField] private string _characterId;
    [SerializeField] private string _displayName;
    [SerializeField, TextArea] private string _description;
    [SerializeField] private Texture2D _portrait;
    [SerializeField] private bool _isUnlockedAtStart;

    public string CharacterId => _characterId;
    public string DisplayName => _displayName;
    public string Description => _description;
    public Texture2D Portrait => _portrait;
    public bool IsUnlockedAtStart => _isUnlockedAtStart;
}
