using GameLab.UI;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.Scenery
{
    public sealed partial class BernChapel
    {
        // 경고창이 읽은 같은 턴과 장비 미리보기를 바닥에도 새긴다.
        public Renderer ordeal;
        static readonly int Arsenal = Shader.PropertyToID("_Arsenal");
        static readonly int Test = Shader.PropertyToID("_Trial");
        static readonly int Ink = Shader.PropertyToID("_Script");
        MaterialPropertyBlock script;

        internal void Erase()
        {
            if (ordeal && ordeal.enabled) ordeal.enabled = false;
        }

        internal void Inscribe(Vector3 home, BossWarning note, MonsterEncounter encounter,
            BattlePack.Outcome aim, int mana, float since, bool still)
        {
            if (!ordeal || !knight || !player) return;
            var actual = encounter.Boss;
            if (actual == null || actual.Move != note.Mark || knight.Changing)
            {
                Erase();
                return;
            }

            bool preview = aim?.Turn?.Round == actual.Round && aim.BossIncoming.HasValue;
            var turn = preview ? aim.Turn : actual;
            int mp = preview ? aim.Mp : mana;
            bool Active(int i) => turn.Alive(i) && turn.AfterBurn(i,
                preview ? aim.Targets[i].Hp : encounter.UnitAt(i).CurrentHp,
                preview ? aim.Targets[i].Condition : encounter.Condition(i)) > 0;

            bool rally = turn.Move == Rally;
            bool linked = turn.Linked || turn.DelayedLance;
            bool echo = turn.Move switch
            {
                Draw => !turn.Opened,
                Overlap => !turn.Cut,
                Brand => !turn.LastHit,
                Muster => mp >= 2,
                _ => linked && Active(1)
            };
            var arms = rally
                ? new Vector4(Active(1) ? 1 : 0, Active(2) ? 1 : 0, Active(3) ? 1 : 0, Active(4) ? 1 : 0)
                : new Vector4((int)turn.Arm, turn.DelayedLance ? (int)BernArm.Lance : (int)turn.Move.Echo(),
                    echo ? 1 : 0, turn.Arm == BernArm.Staff && mp != 0 ? 0 : 1);
            int icons = rally ? 4 : linked ? 2 : 1;
            float charge = note.Done ? 0 : note.Risk == 0 ? .45f : 1;
            var heading = Vector3.ProjectOnPlane(knight.transform.position - home, Vector3.up);
            if (heading.sqrMagnitude < .01f)
            {
                Erase();
                return;
            }
            ordeal.transform.SetPositionAndRotation(home + Vector3.up * .039f, Quaternion.LookRotation(heading));
            script ??= new MaterialPropertyBlock();
            script.SetVector(Arsenal, arms);
            script.SetVector(Test, new Vector4(icons, charge, note.Count, note.Goal));
            script.SetVector(Ink, new Vector4(still ? 3 : since, still ? 0 : age, preview ? 1 : 0, awake));
            ordeal.SetPropertyBlock(script);
            ordeal.enabled = true;
        }
    }
}
