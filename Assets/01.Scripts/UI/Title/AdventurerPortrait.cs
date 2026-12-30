using GameLab.Illustrations;
using UnityEngine;

namespace GameLab.UI
{
    // 초상화와 별빛은 선택창의 기존 Graphic을 쓴다. 재생 중에만 화면 출력을 교체한다.
    internal sealed class AdventurerPortrait
    {
        const string Folder = "GameLab/AdventurerArt/";
        static readonly int Clock = Shader.PropertyToID("_Clock");
        static readonly int Locked = Shader.PropertyToID("_Locked");

        readonly string id;
        readonly AdventureGate.Portrait card;
        readonly Texture2D original, fallback;
        readonly Rect uv;
        readonly Material sealedInk;
        Material paper, light, previousLight;
        LiveIllustration figure;
        double elapsed;
        bool failed;

        internal static AdventurerPortrait Bind(AdventureGate.Portrait owner, Material locked)
        {
            if (!owner.art || owner.art.texture is not Texture2D image) return null;
            string sceneId = image.name switch
            {
                "Adventurer01" => "Adventurer",
                "Clockwork02" => "Clockwork",
                "Spellblade03" => "Spellblade",
                "Lucia04" => "Lucia",
                "Berserker05" => "Berserker",
                "Kunoichi06" => "Kunoichi",
                "Whip07" => "Whip",
                _ => null
            };
            if (sceneId == "Whip" && !Resources.Load<Material>(Folder + sceneId)) return null;
            var fallback = image;
            // 뒤돌아본 자세는 선택창에서만 쓴다.
            if (sceneId == "Kunoichi" && owner.starlight && SystemInfo.graphicsShaderLevel >= 40 &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
            {
                var focus = Resources.Load<Shader>(Folder + "AdventurerFocus");
                var portrait = Resources.Load<Material>(Folder + sceneId);
                if (!focus || !focus.isSupported || !portrait || !portrait.shader || !portrait.shader.isSupported ||
                    portrait.GetTexture("_Source") is not Texture2D pose || pose == image)
                    return null;

                image = pose;
                owner.art.texture = pose;
            }
            return sceneId == null ? null : new AdventurerPortrait(owner, locked, image, fallback, sceneId);
        }

        AdventurerPortrait(AdventureGate.Portrait owner, Material locked, Texture2D image, Texture2D fallback, string sceneId)
        {
            id = sceneId;
            card = owner;
            original = image;
            this.fallback = fallback;
            uv = owner.art.uvRect;
            sealedInk = locked;
        }

        internal void Draw(float dt, bool still)
        {
            if (failed || !card.art || !card.starlight) return;
            if (card.light.alpha <= 0 || card.visibility.alpha <= 0 || !card.art.isActiveAndEnabled)
            {
                if (light || figure != null) Hide();
                return;
            }
            try
            {
                if (!light)
                {
                    var shader = Resources.Load<Shader>(Folder + "AdventurerFocus");
                    if (!shader || !shader.isSupported) { failed = true; return; }
                    light = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    light.SetFloat("_Backdrop", 1);
                    previousLight = card.starlight.material;
                    card.starlight.material = light;
                }
                if (still)
                {
                    StopFigure();
                    light.SetFloat(Clock, 0);
                    return;
                }
                var art = card.art;
                if (figure == null)
                {
                    if (SystemInfo.graphicsShaderLevel < 40 ||
                        !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                    {
                        Hide();
                        failed = true;
                        return;
                    }
                    var source = Resources.Load<Material>(Folder + id);
                    bool economy = SystemInfo.graphicsMemorySize is > 0 and <= 2048 ||
                        Application.targetFrameRate is > 0 and <= 30;
                    figure = LiveIllustration.Open(id, source, original, uv, economy);
                    paper = new Material(light.shader) { hideFlags = HideFlags.HideAndDontSave };
                    art.texture = figure.Frame(0, true, false);
                    art.uvRect = new Rect(0, 0, 1, 1);
                }
                else
                {
                    elapsed += Mathf.Min(dt, .125f);
                    figure.Frame(elapsed, true, false);
                }
                light.SetFloat(Clock, (float)(elapsed % 12));
                // 해금 직후에는 Select가 원화의 재질을 먼저 갱신한다.
                if (art.material != paper)
                {
                    paper.SetFloat(Locked, card.seal.gameObject.activeSelf ? 1 : 0);
                    art.material = paper;
                }
            }
            catch (System.Exception error)
            {
                Hide();
                failed = true;
                if (card.art && card.art.texture == original) card.art.texture = fallback;
                Debug.LogWarning($"{id} 원화를 표시합니다. {error.Message}", card.art);
            }
        }

        void StopFigure()
        {
            if (figure == null) return;
            if (card.art)
            {
                if (card.art.texture == figure.Surface)
                {
                    card.art.texture = original;
                    card.art.uvRect = uv;
                }
                if (card.art.material == paper)
                    card.art.material = card.seal && card.seal.gameObject.activeSelf ? sealedInk : null;
            }
            figure.Dispose();
            figure = null;
            elapsed = 0;
            if (paper) Object.Destroy(paper);
            paper = null;
        }

        internal void Hide()
        {
            StopFigure();
            if (!light) return;
            if (card.starlight && card.starlight.material == light)
                card.starlight.material = previousLight;
            Object.Destroy(light);
            light = previousLight = null;
        }
    }
}
