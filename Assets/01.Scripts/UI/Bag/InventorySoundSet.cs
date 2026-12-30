using UnityEngine;

namespace GameLab.UI
{
    // The inventory can have its own sound palette without changing the shared menu profile.
    [CreateAssetMenu(menuName="GameLab/UI/Inventory Sounds")]
    public sealed class InventorySoundSet : ScriptableObject
    {
        public const string ResourcePath = "GameLab/InventorySounds";

        [System.Serializable]
        public struct Feedback
        {
            public AudioClip button, choose, blink, sale, rare;
            public AudioClip steel, brace, magic, rift, arcane, elixir, hex, relay;
        }

        public Feedback feedback;

        [System.Serializable]
        public struct Surface
        {
            public AudioClip weapon, armor, gem, consumable;
            public AudioClip For(ItemCategory category) => category switch {
                ItemCategory.Weapon => weapon,
                ItemCategory.Armor => armor,
                ItemCategory.Gem or ItemCategory.Support or ItemCategory.Event => gem,
                _ => consumable
            };
        }

        public AudioClip select, confirm, discard, link, fill;
        public AudioClip[] lift, enhance;
        public Surface bag, turn;
        public AudioClip[] floorWeapons, floorArmor, floorGems, floorConsumables;
        public AudioClip expand;
    }
}
