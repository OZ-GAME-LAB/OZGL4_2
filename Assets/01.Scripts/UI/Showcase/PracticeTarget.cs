using System;
using UnityEngine;

namespace GameLab.UI
{
    // UI 테스트 씬에만 존재하는 연습 상대. 본편 전투, 재화, 저장 데이터를 건드리지 않는다.
    public sealed class PracticeTarget : IItemTarget
    {
        public const int MaxMana = 5, MaxHealth = 48, MaxEnemy = 80;
        public int Health { get; private set; } = 30;
        public int Enemy { get; private set; } = MaxEnemy;
        public int Mana { get; private set; } = MaxMana;
        public int Block { get; private set; }
        public int Turn { get; private set; } = 1;
        public int Burn { get; private set; }
        public int Weaken { get; private set; }
        public int Boost { get; private set; }
        int burning, weakened, boosted;

        public static bool Supports(ItemRecord data)=>data.Effect is EffectKey.PhysicalDamage or EffectKey.Pierce or
            EffectKey.ArcaneDamage or EffectKey.Block or EffectKey.Weaken or EffectKey.Burn or EffectKey.Boost or
            EffectKey.Mana or EffectKey.Heal or EffectKey.SiegeHammer or EffectKey.WindBow or EffectKey.SteelCrossbow or
            EffectKey.Flail or EffectKey.Censer or EffectKey.MassWeaken or EffectKey.Crescent or EffectKey.Ember;

        public bool TryApply(ItemRecord data,int value,out string result)
        {
            if (Mana < data.manaCost) { result = "마나가 부족합니다. 다음 턴을 시작하세요."; return false; }
            if (Health == 0 || Enemy == 0) { result = "다음 턴을 눌러 다시 연습하세요."; return false; }
            switch (data.effectKey)
            {
                case "PhysicalDamage":
                case "SiegeHammer":case "WindBow":case "SteelCrossbow":case "Flail":
                case "ArcaneDamage":case "Censer":case "Pierce":
                    int damage = Mathf.Max(0, value + (data.category==ItemCategory.Weapon ? Boost : 0) -
                        (data.effectKey=="PhysicalDamage" ? 2 : 0));
                    Enemy = Mathf.Max(0,Enemy-damage);
                    result = data.effectKey=="PhysicalDamage" ? $"방어 2 적용 후 피해 {damage}" : $"연습 피해 {damage}";
                    break;
                case "Ember":case "Burn":
                    Burn = value + Boost;
                    burning = Math.Max(1,data.duration);
                    result = $"{burning}턴 동안 매 턴 피해 {Burn}";
                    break;
                case "Crescent":case "Block":
                    Block += value;
                    result = $"이번 턴 방어도 +{value}";
                    break;
                case "MassWeaken":case "Weaken":
                    Weaken = value;
                    weakened = Math.Max(1,data.duration);
                    result = $"{weakened}턴 동안 적 공격력 -{value}";
                    break;
                case "Heal":
                    if (Health >= MaxHealth) { result = "이미 체력이 가득 찼습니다."; return false; }
                    value = Math.Min(MaxHealth-Health,value);
                    Health += value;
                    result = $"체력 +{value}";
                    break;
                case "Mana":
                    if (Mana >= MaxMana) { result = "이미 마나가 가득 찼습니다."; return false; }
                    value = Math.Min(MaxMana-Mana,value);
                    Mana += value;
                    result = $"마나 +{value}";
                    break;
                case "Boost":
                    Boost = value;
                    boosted = Math.Max(1,data.duration);
                    result = $"{boosted}턴 동안 무기 공격력 +{value}";
                    break;
                default:
                    result = "연습 상대가 지원하지 않는 효과입니다.";
                    return false;
            }
            Mana -= data.manaCost;
            return true;
        }

        public string NextTurn()
        {
            if (Health == 0 || Enemy == 0)
            {
                Health = MaxHealth;
                Enemy = MaxEnemy;
                Turn = 1;
                Burn = Weaken = Boost = burning = weakened = boosted = Block = 0;
                Mana = MaxMana;
                return "다시 연습합니다.";
            }
            int dot = Math.Min(Burn,Enemy);
            Enemy -= dot;
            int damage = Enemy == 0 ? 0 : Math.Max(0,6-Weaken-Block);
            Health = Math.Max(0,Health-damage);
            if (burning > 0 && --burning == 0) Burn = 0;
            if (weakened > 0 && --weakened == 0) Weaken = 0;
            if (boosted > 0 && --boosted == 0) Boost = 0;
            Turn++;
            Block = 0;
            Mana = MaxMana;
            return $"받은 피해 {damage}   ·   적 지속 피해 {dot}";
        }
    }
}
