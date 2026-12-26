using UnityEngine;

// 판정과 도착 신호는 공통 투사체가 맡고, 광전사는 실제 비행 시간으로 이펙트만 진행한다.
public partial class PlayerProjectileEffect
{
    BerserkerActor _berserker;
    BerserkerEffects _emberFx;
    bool _greatswordLanded;
    internal float FlightProgress => _isFlying ? Mathf.Clamp01(_elapsed / _flightDuration) : _isBursting ? 1 : 0;

    void BeginGreatsword()
    {
        if (!_emberFx) _emberFx = GetComponent<BerserkerEffects>();
        _greatswordLanded = false;
        Vector3 start = transform.position;
        Vector3 axis = Vector3.ProjectOnPlane(_targetPoint - start, Vector3.up);
        float range = axis.magnitude;
        Vector3 aim = range > .01f ? axis / range : transform.forward;
        if (_style == AttackStyle.Magic)
        {
            _startPoint = start + aim * Mathf.Min(.75f, range * .18f);
            // 네 지점의 파열과 적 발밑의 도착음은 같은 비행 시간을 쓴다.
            _flightDuration = Mathf.Clamp(range / 27.8f, .234f, .31f);
            if (_emberFx) _emberFx.Rupture(_startPoint, _targetPoint, aim, _flightDuration);
        }
        else
        {
            // 검을 휘두르는 시간은 그대로 두고, 먼 표적에서 파동이 늘어지지 않게 한다.
            _flightDuration = Mathf.Clamp(Vector3.Distance(_startPoint, _targetPoint) / 27f, .174f, .196f);
            if (_emberFx) _emberFx.LaunchWave(_startPoint, aim, _flightDuration);
        }
    }

    void GreatswordFlight()
    {
        if (!_emberFx || _greatswordLanded) return;
        if (_style == AttackStyle.Ranged)
        {
            float t = _isFlying ? _elapsed / _flightDuration : 1f;
            _emberFx.MoveWave(Vector3.Lerp(_startPoint, _targetPoint, t), !_isFlying);
        }
        if (_isFlying) return;
        _greatswordLanded = true;
        _emberFx.Land(_targetPoint, _style == AttackStyle.Magic);
    }
}
