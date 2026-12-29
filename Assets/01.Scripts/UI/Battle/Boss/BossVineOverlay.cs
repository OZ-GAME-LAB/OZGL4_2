using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Animation only. The inventory entry and input remain on the original grid.
    internal sealed class BossVineOverlay : MonoBehaviour
    {
        [SerializeField]
        internal Canvas layer;
        [SerializeField]
        internal Image shade, icon;
        [SerializeField]
        internal CanvasRenderer tendril;
    }
}
