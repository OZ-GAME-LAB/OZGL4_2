using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameLab.UI
{
    // 전투 카메라의 깊이를 읽고 인물의 실루엣만 그린다. 무기와 공격 연출은 원래 재질을 사용한다.
    internal sealed class BattleAura : ScriptableRenderPass
    {
        readonly Material light;
        readonly List<(SkinnedMeshRenderer part, int sections)> pieces = new(16);
        Animator rig;
        int number, motes;
        float fade;

        static readonly int Dye = Shader.PropertyToID("_AuraDye");
        static readonly int High = Shader.PropertyToID("_AuraHigh");
        static readonly int Tune = Shader.PropertyToID("_AuraTune");
        static readonly int Origin = Shader.PropertyToID("_AuraOrigin");
        static readonly int Spread = Shader.PropertyToID("_Spread");

        internal BattleAura()
        {
            var shader = Resources.Load<Shader>("BattleAura");
            if (shader && shader.isSupported) light = CoreUtils.CreateEngineMaterial(shader);
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        internal void Release() => CoreUtils.Destroy(light);

        void Bind(Animator model, int id)
        {
            rig = model;
            number = id;
            fade = 0;
            pieces.Clear();
            (Vector3 dye, Vector3 high) = id switch
            {
                1 => (new Vector3(1f,.53f,.112f), new Vector3(1f,.864f,.444f)),
                2 => (new Vector3(.06f,.76f,1f), new Vector3(1f,.59f,.13f)),
                3 => (new Vector3(.215f,.417f,1f), new Vector3(.54f,.881f,1f)),
                4 => (new Vector3(1f,.041f,.243f), new Vector3(.787f,.16f,1f)),
                5 => (new Vector3(1f,.142f,.022f), new Vector3(1f,.53f,.071f)),
                6 => (new Vector3(.029f,.878f,.49f), new Vector3(.31f,.97f,.93f)),
                _ => (Vector3.zero, Vector3.zero)
            };
            if (dye == Vector3.zero) return;
            light.SetVector(Dye, dye);
            light.SetVector(High, high);

            // 손에 붙인 고정 메시와 별개로, 리그에 포함된 검과 단검도 제외한다.
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!part.sharedMesh || part.name is "Meridian" or "Fang_L" or "Fang_R" or "SK_LUCIA_BOW"
                    or "RustOath038" or "FlatSilver" or "Weapon_SS_Sword") continue;
                if (part.GetComponentInParent<Animator>() != rig) continue;
                pieces.Add((part, part.sharedMesh.subMeshCount));
            }
        }

        static bool Visible(Renderer part) => part && part.enabled && part.gameObject.activeInHierarchy && !part.forceRenderingOff;

        internal void Draw(Camera camera, Animator model, int id, bool attacking, bool reduced)
        {
            if (!light || !model || !model.isActiveAndEnabled) return;
            if (rig != model || number != id) Bind(model, id);
            fade = Mathf.MoveTowards(fade, attacking ? 0f : 1f, Time.deltaTime * (attacking ? 10f : 2.6f));
            if (fade <= 0f || (attacking && id == 4)) return;
            bool visible = false;
            foreach (var piece in pieces)
                if (Visible(piece.part)) { visible = true; break; }
            if (!visible) return;
            var center = model.transform.position + Vector3.up * .94f;
            light.SetVector(Origin, center);
            light.SetVector(Tune, new Vector4(id, fade, reduced ? 0 : Time.time, 0));
            motes = reduced ? 0 : 9;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        sealed class DrawData { public BattleAura aura; public TextureHandle mask; public Rect region; }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var view = frame.Get<UniversalResourceData>();
            var desc = graph.GetTextureDesc(view.activeColorTexture);
            var camera = frame.Get<UniversalCameraData>().camera;
            var center = camera.WorldToViewportPoint(light.GetVector(Origin));
            if (center.z <= 0f) return;
            float pixels = desc.height * Mathf.Abs(camera.projectionMatrix.m11) * .5f / (camera.orthographic ? 1f : center.z);
            float x = center.x * desc.width, y = center.y * desc.height;
            float r = 1.48f * pixels + 16;
            var region = Rect.MinMaxRect(Mathf.Max(0, x - r), Mathf.Max(0, y - r),
                Mathf.Min(desc.width, x + r), Mathf.Min(desc.height, y + r));
            if (region.width <= 0 || region.height <= 0) return;
            light.SetVector(Spread, new Vector4(x, y, pixels / 258f, 258f / pixels));

            desc.name = "Hero silhouette";
            desc.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm;
            desc.clearBuffer = true;
            desc.clearColor = Color.clear;
            var mask = graph.CreateTexture(desc);
            using (var pass = graph.AddRasterRenderPass<DrawData>("Aura silhouette", out var data))
            {
                data.aura = this;
                pass.SetRenderAttachment(mask, 0);
                pass.SetRenderAttachmentDepth(view.activeDepthTexture, AccessFlags.Read);
                pass.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
                {
                    foreach (var (part, sections) in draw.aura.pieces)
                    {
                        if (!Visible(part)) continue;
                        for (int i = 0; i < sections; i++) ctx.cmd.DrawRenderer(part, draw.aura.light, i, 0);
                    }
                });
            }

            using (var pass = graph.AddRasterRenderPass<DrawData>("Aura light", out var data))
            {
                data.mask = mask;
                data.region = region;
                data.aura = this;
                pass.UseTexture(mask);
                pass.SetRenderAttachment(view.activeColorTexture, 0, AccessFlags.ReadWrite);
                pass.SetRenderAttachmentDepth(view.activeDepthTexture, AccessFlags.Read);
                pass.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
                {
                    var a = draw.aura;
                    ctx.cmd.EnableScissorRect(draw.region);
                    Blitter.BlitTexture(ctx.cmd, draw.mask, new Vector4(1, 1, 0, 0), a.light, 2);
                    ctx.cmd.DisableScissorRect();
                    if (a.motes != 0)
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, a.light, 1, MeshTopology.Triangles, 6 * a.motes);
                });
            }
        }
    }
}
