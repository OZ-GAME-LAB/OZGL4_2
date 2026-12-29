using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        bool supportGiven;
        void Assist()
        {
            bool bud = beat.Ally == BossAlly.Bud, shell = beat.Ally == BossAlly.Shell, ward = shell || beat.Ally == BossAlly.Ash;
            bool hit = beat.StrikingSupport;
            int healed = beat.BossHpChange;
            int blocked = BossTurn.Protection(beat.Ally);
            var sea = new Color(.31f, .81f, 1.05f);
            var honey = new Color(.66f, .96f, .19f);
            var tint = ward ? sea : honey;
            var socket = beat.Origin;
            bool gain = beat.HasGift;
            float u = beat.Phase;
            bool reacted = beat.Blocked;
            float contact = beat.ContactAt;
            if (hit && beat.FollowTime < .005f)
            {
                var origin = socket + (playerCenter - socket).normalized * .13f;
                if (u < .34f || !shotOriginSet)
                {
                    launchSocket = origin;
                    shotOriginSet = true;
                    AccentOnce(Accent.Tension, .29f);
                    particles.DrawIn(origin, tint, clock, Ease(.01f, .33f, u) * .84f, .64f);
                }
                else
                    AccentOnce(bud ? Accent.Sting : Accent.CastBark, .37f);
                float fly = InverseLerp(.34f, contact, u);
                var p = Vector3.Lerp(launchSocket, playerCenter, fly) + Vector3.up * (.28f * Sin(fly * PI));
                var v = playerCenter - launchSocket + Vector3.up * (.28f * PI * Cos(fly * PI));
                var after = InverseLerp(contact, 1, u);
                float k = Ease(.035f, .34f, u) * (1 - Ease(0, .16f, after));
                if (k > .005f)
                {
                    if (bud)
                        matter.Seed(p, v, k * .91f, honey, 1, false);
                    else
                        matter.LooseBark(p, Quaternion.AngleAxis(fly * 305, cameraRight) * Quaternion.LookRotation(v), k * .59f, .29f);
                    if (fly > 0)
                        particles.Comet(p, v, clock, tint, k * .6f, 1);
                }

                if (beat.Landed)
                {
                    AccentOnce(reacted ? Accent.Buckle : Accent.Splinter, .37f);
                    particles.Opening(playerCenter, after, reacted ? frost : tint, .78f);
                }
            }

            float sub = hit ? beat.FollowTime : beat.Elapsed;
            if (sub >= 0 && gain)
            {
                if (sub >= (ward ? .154f : .175f))
                    PlayOnce(ward ? (shell ? Foley.Ward : Foley.Mail) : Foley.Mend);
                socket = Offer(socket, hit, ward, sub);
                AccentOnce(ward ? Accent.Glide : Accent.Drink, .28f);
                var u1 = Ease(.08f, .607f, sub);
                var f = Ease(0, .14f, sub) * (1 - Ease(.55f, .939f, sub));
                var to = breast + stageEye * .52f;
                var tip = Vector3.Lerp(socket, to, u1) + Vector3.up * (Sin(u1 * PI) * .57f);
                if (u1 > .01f && f > .01f)
                {
                    particles.Transfer(socket, tip, sub * 1.5f, tint, f, .29f);
                    particles.Comet(tip, to - socket, clock, tint, f * .71f, 2);
                    if (!ward)
                        matter.Sap(socket, tip, f, true);
                }

                if (sub > .565f)
                {
                    var flare = InverseLerp(.565f, hit ? 1.03f : 1.16f, sub);
                    float intensity = Ease(.55f, .66f, sub) * (1 - Ease(.72f, 1.09f, sub));
                    if (ward)
                    {
                        matter.Ward(intensity);
                        particles.Rime(breast, 1.87f, intensity, clock);
                    }

                    particles.Opening(to, flare, tint, 1.12f);
                    if (!supportGiven)
                    {
                        supportGiven = true;
                        var vitals = (Vector2)hud.DamageOrigin(0);
                        if (ward)
                            hud.Impact("보호막 +" + blocked, vitals, sea, false);
                        else
                        {
                            var bossUnit = encounter.UnitAt(0);
                            if (bossUnit)
                                hud.Guide?.ShowHealth(0, bossUnit.CurrentHp);
                            hud.ShowValue(BattleValue.Heal, healed, vitals, false);
                        }

                        AccentOnce(ward ? Accent.Buckle : Accent.Surge, .4f);
                    }
                }
            }
        }
    }
}
