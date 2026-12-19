using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UISoundProfile")]
    public sealed class UISoundProfile : ScriptableObject
    {
        public AudioClip select, expand, hit, jingle;
        [SerializeField] AudioClip button;
        public AudioClip ButtonClick => button;

        public BattleItemCue.ItemSounds items;

        [Range(0,1)] public float volume = .35f;
        [Min(0)] public float cooldown = .12f;
    }
}
