using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal AdventurerFarewell FarewellLine => fallShot?.Farewell;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void LastWords()
        {
            WhenCreated(() => Run.FarewellLine, page =>
            {
                // Prepare the one authored caption before Center() takes the animation's
                // rest sample. Leave the plate, title, reveal curve, chimes and camera alone.
                var sentence = page.transform.Find("Farewell/Last words").GetComponent<TextMeshProUGUI>();
                sentence.OnPreRenderText += data =>
                {
                    if (!HasQuotes(data))
                        return;
                    var first = data.characterInfo[0];
                    var last = data.characterInfo[data.characterCount - 1];
                    SpaceQuote(data, first, -1);
                    SpaceQuote(data, last, 1);
                };
                Listen(sentence, _ =>
                {
                    var data = sentence.textInfo;
                    if (!HasQuotes(data))
                        return;
                    // Letters() supplies a fresh per-character alpha and warm sweep.
                    // Retain both, changing the ink on just the two quote marks.
                    bool dirty = ColourQuote(data, data.characterInfo[0]);
                    dirty |= ColourQuote(data, data.characterInfo[data.characterCount - 1]);
                    if (dirty)
                        sentence.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
                });
            });
        }

        static bool HasQuotes(TMP_TextInfo info)
        {
            if (info == null || info.characterCount < 3 || info.characterInfo.Length < info.characterCount)
                return false;
            var left = info.characterInfo[0];
            var right = info.characterInfo[info.characterCount - 1];
            return left.character == '“' && right.character == '”' && left.isVisible && right.isVisible;
        }

        static void SpaceQuote(TMP_TextInfo info, TMP_CharacterInfo ch, int side)
        {
            var mesh = info.meshInfo[ch.materialReferenceIndex];
            int k = ch.vertexIndex;
            if (mesh.vertices == null || k + 3 >= mesh.vertices.Length)
                return;
            var pivot = (mesh.vertices[k] + mesh.vertices[k + 2]) * .5f;
            var offset = Vector3.right * side * 15;
            for (int i = k; i < k + 4; i++)
                mesh.vertices[i] += offset + .29f * (mesh.vertices[i] - pivot);
        }

        static bool ColourQuote(TMP_TextInfo data, TMP_CharacterInfo ch)
        {
            var tint = data.meshInfo[ch.materialReferenceIndex].colors32;
            int start = ch.vertexIndex;
            if (tint == null || tint.Length < start + 4 || tint[start].a == 0)
                return false;
            float amount = Mathf.InverseLerp(193, 200, tint[start].b);
            var warm = Color.Lerp(new Color32(192, 128, 83, 255), new Color32(234, 169, 99, 255), amount);
            var tip = Color.Lerp(new Color32(246, 203, 139, 255), new Color32(255, 235, 197, 255), amount);
            for (int i = 0; i < 4; i++)
            {
                Color32 next = i == 1 || i == 2 ? tip : warm;
                next.a = tint[start + i].a;
                tint[start + i] = next;
            }

            return true;
        }
    }
}
