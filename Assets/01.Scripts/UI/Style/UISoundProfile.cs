using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UISoundProfile")]
    public sealed class UISoundProfile : ScriptableObject
    {
        public AudioClip select, expand, hit, jingle;
        [SerializeField] AudioClip button;
        AudioClip resolvedButton;

        // The optional local sound pack overrides only the common button press.
        public AudioClip ButtonClick
        {
            get
            {
                if (!resolvedButton)
                    resolvedButton = Resources.Load<AudioClip>("GameLab/ButtonPress") ?? button;
                return resolvedButton;
            }
        }

        [Range(0,1)] public float volume = .35f;
        [Min(0)] public float cooldown = .12f;
    }
}
