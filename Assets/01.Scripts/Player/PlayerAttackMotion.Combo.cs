using System;
using System.Threading;
using UnityEngine;

public partial class PlayerAttackMotion
{
    PlayerCombo sequence;
    internal bool CanCombo => isActiveAndEnabled && _playerAnimation && _playerAnimation.isActiveAndEnabled &&
        _playerAnimation.VisualAnimator && !_playerAnimation.Clockwork &&
        _playerAnimation.Adventurer is 1 or 3 or 4 or 5 or 6;

    internal void FinishRecovery()
    {
        if (sequence && sequence.enabled && sequence.CanAct) EndCombo();
    }

    internal void WarmCombo()
    {
        FinishRecovery();
        if (!CanCombo) return;
        if (!sequence) sequence = gameObject.AddComponent<PlayerCombo>();
        StartCoroutine(sequence.Warm(this, _playerAnimation));
    }

    internal bool StartCombo(AttackStyle style, Transform target, Vector3 point, Action contact,
        PlayerCombo.Input next, Func<Vector3> aim, CancellationToken token)
    {
        FinishRecovery();
        if (_isAttacking || !CanCombo || token.IsCancellationRequested || !target) return false;
        if (!sequence) sequence = gameObject.AddComponent<PlayerCombo>();
        if (!sequence.Bind(_playerAnimation, _moveRoot, style)) return false;
        _attackToken = token;
        _isAttacking = true;
        _attackStyle = style;
        ArmStrike(point, contact);
        try
        {
            sequence.Begin(this,target,next,aim,contact);
            return true;
        }
        catch
        {
            EndCombo();
            throw;
        }
    }

    internal void ArmStrike(Vector3 point, Action contact)
    {
        if (_playerAnimation.Spellblade && _attackStyle == AttackStyle.Melee) point.y = _moveRoot.position.y+1.02f;
        _targetPoint = point;
        _onContact = contact;
        _isImpactReceived = _isImpactApplied = _isFinishReceived = false;
        _playerAnimation.BeginStrike();
        if (_attackStyle == AttackStyle.Melee && _swordEffect && !_playerAnimation.Assassin)
            _swordEffect.StartSwing();
    }

    internal AdventurerMotion StartAdventurer(PlayerWeaponVisual gear, Quaternion facing)
    {
        if (!_form) _form = gameObject.AddComponent<AdventurerMotion>();
        Vector3 stand = _attackStyle == AttackStyle.Melee ?
            CalculateAttackPosition(_moveRoot.position,_targetPoint,true) : _moveRoot.position;
        _form.Begin(_playerAnimation.VisualAnimator,gear,_attackStyle,stand,facing,_targetPoint,_playerAnimation.ActiveTurn);
        if (_attackStyle == AttackStyle.Melee) _playerAnimation.PlayAttack(_attackStyle);
        return _form;
    }

    internal bool CancelCombo => _attackToken.IsCancellationRequested || (_playerStatus && _playerStatus.IsDead);
    internal bool ComboHit => _isImpactApplied;

    internal void StrikeFrame(bool released, bool arrived)
    {
        if (_isImpactApplied) return;
        if (!_isImpactReceived && (arrived || released && CanLaunchProjectile()))
            _playerAnimation.OnAttackImpacted();
        if (arrived && _isImpactReceived && !_isImpactApplied && (!Projectile || !Projectile.IsFlying))
            ApplyImpact();
    }

    internal void EndCombo()
    {
        if (!sequence || !sequence.enabled) return;
        try { sequence.End(); }
        finally
        {
            if (_swordEffect && _attackStyle == AttackStyle.Melee && _playerAnimation && !_playerAnimation.Assassin)
                _swordEffect.StopSwing();
            _onContact = null;
            _attackToken = default;
            _isAttacking = false;
        }
    }
}
