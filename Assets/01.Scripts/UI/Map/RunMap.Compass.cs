using System;
using System.Collections.Generic;
using Dungeon;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunMap
    {
        internal UiPanel MapPage => page;

        Sprite travellerCompass, initialOrigin;
        RectTransform entrancePlate;
        Image startFrame;
        Vector2 plateHome, captionHome;
        Color frameInk, captionInk;
        internal void SetCompass(Sprite emblem)
        {
            if (!travellerCompass)
            {
                initialOrigin = origin.sprite;
                entrancePlate = (RectTransform)origin.transform.Find("Entrance plate");
                startFrame = entrancePlate.GetComponent<Image>();
                plateHome = entrancePlate.anchoredPosition;
                captionHome = originCaption.rectTransform.anchoredPosition;
                frameInk = startFrame.color;
                captionInk = originCaption.color;
            }

            travellerCompass = emblem;
            foreach (var pin in pins)
                if (pin.node != null)
                    ConfigureCompass(pin);
            Pose();
        }

        void ConfigureCompass(Pin pin)
        {
            if (!travellerCompass)
                return;
            if (pin.here)
            {
                pin.badge.sprite = travellerCompass;
                if (pin.control.TryGetComponent<ButtonFinish>(out var trim) && trim.trim)
                    trim.trim.enabled = false;
            }
            else
            {
                CenterAt(pin.caption, new Vector2(0, -80), new Vector2(174, 40));
                CenterAt(pin.label.rectTransform, new Vector2(0, -80), new Vector2(166, 38));
                pin.label.fontSizeMin = 18;
            }
        }

        void StyleOrigin()
        {
            bool first = map.Current == null;
            origin.sprite = first ? travellerCompass : initialOrigin;
            origin.rectTransform.sizeDelta = Vector2.one * 65;
            float delta = first ? 6 : 0;
            float room = Row(0) + rectTransform.rect.height * .5f + plateHome.y - delta;
            float fade = first ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(19, 54, room)) : 1;
            startFrame.color = Fade(frameInk, fade);
            originCaption.color = first ? Fade(new Color32(191, 246, 226, 255), fade) : captionInk;
            entrancePlate.anchoredPosition = plateHome - Vector2.up * delta;
            originCaption.rectTransform.anchoredPosition = captionHome - Vector2.up * delta;
        }

        void StyleCurrent(Pin pin, Vector2 p, float caption)
        {
            float scale = Mathf.Max(.4f, pin.rect.localScale.x);
            const float width = 145;
            float fit = MarkerScale(p.x);
            float y = 64 - (1 - fit) * 38;
            float safe = (rectTransform.rect.width - width) * .5f - 4;
            var local = new Vector2(Mathf.Clamp(p.x, -safe, safe) - p.x, -y) / scale;
            CenterAt(pin.caption, local, new Vector2(width, 35) / scale);
            CenterAt(pin.label.rectTransform, local, new Vector2(width - 16, 32) / scale);
            pin.label.fontSizeMin = 14.35f / scale;
            pin.label.fontSizeMax = 18 / scale;
            pin.badge.rectTransform.sizeDelta = Vector2.one * (fit * 67 / scale);
            pin.label.color = new Color32(191, 246, 226, 255);
            float room = p.y + rectTransform.rect.height * .5f - y;
            float opacity = Mathf.Min(caption, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 51, room)));
            pin.label.alpha = opacity;
            if (pin.strip.color.a > 0)
                pin.strip.color = new Color(1, 1, 1, opacity);
        }

        float MarkerScale(float x)
        {
            float half = rectTransform.rect.width * .5f;
            const float extent = 46;
            return Mathf.Clamp01((half - Mathf.Abs(x) - 1.5f) / extent);
        }

        void Traveller(VertexHelper mesh, Vector2 p, float pad)
        {
            float a = Edge(p.y) * ShowRow(p, pad);
            if (a <= .001f)
                return;
            float fit = MarkerScale(p.x);
            Color ink = Fade(new Color32(46, 22, 16, 255), a);
            Color gold = Fade(new Color32(241, 193, 111, 255), a);
            Color well = Fade(new Color32(9, 49, 53, 255), a);
            Color jade = Fade(new Color32(60, 171, 151, 255), a);
            Color mint = Fade(new Color32(200, 249, 225, 255), a);
            RunMapInk.Disc(mesh, p + Vector2.down * 5, 47 * fit, Fade(new Color(.14f, .06f, .025f, .66f), a), .58f, 64);
            const int segments = 128, stops = 12;
            var brass = new Color32(145, 79, 28, 255);
            var gloss = new Color32(255, 235, 165, 255);
            var clear = ink;
            clear.a = 0;
            for (int i = 0; i <= segments; i++)
            {
                float u = 2 * Mathf.PI * i / segments;
                Vector2 d = new Vector2(Mathf.Cos(u), Mathf.Sin(u));
                var ray = d * fit;
                float light = Mathf.Clamp01(.51f + d.y * .49f - d.x * .21f);
                var face = Fade(Color.Lerp(brass, gloss, light), a);
                var under = Fade(Color.Lerp(brass, gloss, 1 - light), a);
                var ground = Fade(Color.Lerp(new Color32(6, 29, 36, 255), new Color32(22, 86, 82, 255), light), a);
                int n = mesh.currentVertCount;
                void EdgeAt(float r, Color colour) => mesh.AddVert(p + ray * r, colour, Vector2.zero);
                EdgeAt(0, well);
                EdgeAt(23, ground);
                EdgeAt(30, well);
                EdgeAt(30.8f, Color.Lerp(jade, well, light * .61f));
                EdgeAt(31.9f, well);
                EdgeAt(33.1f, ink);
                EdgeAt(34.2f, under);
                EdgeAt(35.1f, ink);
                EdgeAt(36.1f, face);
                EdgeAt(37.6f, face);
                EdgeAt(38.3f, ink);
                EdgeAt(39.6f, clear);
                if (i == 0)
                    continue;
                for (int k = n; k < n + stops - 1; k++)
                {
                    mesh.AddTriangle(k - stops, k, k + 1);
                    mesh.AddTriangle(k - stops, k + 1, k - stops + 1);
                }
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                var stud = p + Vector2.right * (36 * sign * fit);
                RunMapInk.Lozenge(mesh, stud, Vector2.right, 10 * fit, 5.7f * fit, ink);
                RunMapInk.Lozenge(mesh, stud, Vector2.right, 7.9f * fit, 4.2f * fit, gold);
                RunMapInk.Disc(mesh, stud, 4.1f, well, .84f, 20);
                RunMapInk.Disc(mesh, stud, 3.1f, jade, .78f, 20);
                RunMapInk.Disc(mesh, stud + new Vector2(-.75f, .9f), 2, mint, .55f, 12);
            }
        }
    }
}
