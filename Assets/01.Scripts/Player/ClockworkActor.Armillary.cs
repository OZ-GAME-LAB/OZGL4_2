using GameLab.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Object = UnityEngine.Object;

public sealed partial class ClockworkActor
{
    sealed partial class Meridian
    {
        const float Tau = 6.28318530718f;
        Vector3 cx = default, cy = default, eye = default;
        Vector3 Ax(Vector3 x, Vector3 y, float a) => x * Mathf.Cos(a) + y * Mathf.Sin(a);
        float Ramp(float x, float lo, float hi) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, x));
        float Pulse(float x, float a, float b, float c, float d) => Ramp(x, a, b) * (1 - Ramp(x, c, d));
        const float meridianR = .190f, wheelR = .210f, gearDepth = .087f, shaftR = .143f, globeR = .084f;
        const float mainBearing = .322f, crankRadius = .0285f, rodLength = .102f;
        const int housingBone = 0, wheelBone = 1, spokeBone = 2, conRod = 4, crossHead = 6, spool = 8, yoke = 10, cradle = 11, globe = 12, needle = 13, keeper = 14, countBones = 16;
        Vector3 Xrad = Vector3.right, Yrad = Vector3.up, Zrad = Vector3.forward, Orr = Vector3.zero;
        const float restStep = .428f / 60f;
        float flywheelValue, traveller, surge, releaseTrail;
        float angleClock, gearTurn, inputSpring, stopLoad, backRoll, upperLift, spoolBase, clutch;
        float outerTurn, innerTurn, orbTurn;
        Vector3 axisL, axisUp, axisBack, spineLock, heart;
        int driveIndex = -1;
        readonly Vector3[] valvePorts = new Vector3[2], ventAxes = new Vector3[2];
        readonly float[] portLift = new float[2];
        Color hotWire = new Color(1f, .648f, .134f), fluxBlue = new Color(.036f, .45f, 1f), lightBlue = new Color(.23f, .857f, 1f);
        Color volt = new(.036f, .70f, 1f), ice = new(.27f, .97f, 1f), amber = new(1f, .39f, .046f);
        void PosePart(int k, Vector3 pos, Vector3 forward, Vector3 up)
        {
            axles[k].SetPositionAndRotation(pos, Quaternion.LookRotation(forward, up));
        }

        Vector3 FixedHub(int j)
        {
            float angle = j == 0 ? Mathf.PI - .16f : .16f;
            return Ax(Xrad, Yrad, angle) * (wheelR * 4 / 3) - Zrad * gearDepth;
        }

        Vector3 PortLine(int j) => (Zrad * .875f + Xrad * ((j == 0 ? -1 : 1) * .443f) - Yrad * .258f).normalized;
        Vector3 ExhaustSeat(int j) => FixedHub(j) + Zrad * .031f - Yrad * .157f;
        float IndexTurn(float p)
        {
            p = C(p);
            float pin = 3 * p;
            float detent = (Mathf.Floor(pin) + Ramp(pin - Mathf.Floor(pin), .14f, .90f)) / 3;
            return Mathf.Lerp(p, detent, .47f);
        }

        void TurnWheel(int i)
        {
            driveIndex = i;
            var shot = banks[i];
            float t = nowTick - shot.launch;
            float h = nowTick - shot.hit;
            inputSpring = IndexTurn(beamPhase);
            float hold = Pulse(t, -9, -4, -2, .1f);
            float after = Pulse(t, 0, 2, 2.5f, 6);
            float c = Pulse(t, -5, -1, .7f, 3f);
            stopLoad = Mathf.Max(hold, c);
            clutch = hold - .29f * after;
            float overrun = doneTick <= 0 ? 0 : Ramp(h, 7, 20) * .16f;
            // Five teeth per discharge. Step remains below half a tooth per 60 Hz sample.
            gearTurn = spoolBase - (Tau * 5 / 24f) * (i + inputSpring) - .034f * clutch - overrun;
            float startup = Mathf.Min(6, nowTick);
            float restDrive = startup - CoastInto(startup, 6);
            if (doneTick > 0)
                restDrive += CoastInto(h - 12, 13);
            gearTurn -= restDrive * restStep;
            angleClock = gearTurn;
        }

        Color Signature(int i)
        {
            if (i < 0 || i >= banks.Count)
                return new Color(.046f, .48f, 1f);
            var q = banks[i];
            if (q.kind == 0)
                return new Color(1f, .391f, .053f);
            if (q.kind == 1)
                return new Color(.039f, .86f, 1f);
            return q.id == 11005 ? new Color(1f, .218f, .054f) : new Color(.603f, .208f, 1f);
        }

        float CoastInto(float x, float duration)
        {
            if (x <= 0)
                return 0;
            var a = C(x / duration);
            return duration * a * a * a * (1 - .5f * a) + Mathf.Max(0, x - duration);
        }

        // Each blue valve has a positive seat and a fixed guide on the housing. 
        // The linkage resolves actual rod length rather than scaling the mesh.
        int WorkingVent(int i)
        {
            var q = banks[i];
            return ((q.kind == 0 || q.clip == "Sighting" ? 1 : 0) + i) & 1;
        }

        float PressureCycle(int side, bool live)
        {
            if (!live)
                return 0;
            int i = driveIndex;
            var q = banks[i];
            float t = nowTick - q.launch, h = nowTick - q.hit;
            float push = q.clip == "Heavy" ? Pulse(h, -34, -31, -28, -22) : 0;
            float shoot = (WorkingVent(i) == side ? 1 : .49f) * Pulse(t, -4, 0, 1, 6);
            float prev = i > 0 ? nowTick - banks[i - 1].hit : 100;
            float kick = i > 0 && side != WorkingVent(i - 1) ? Pulse(prev, 0, 1.95f, 4, 9) : 0;
            if (i > 0 && prev < 7)
            {
                float u = nowTick - banks[i - 1].launch;
                shoot = Mathf.Max(shoot, (WorkingVent(i - 1) == side ? 1 : .49f) * Pulse(u, -4, 0, 1, 6));
            }

            float vent = doneTick <= 0 ? 0 : Pulse(h, 4, 8.3f, 11, 17);
            float dash = doneTick > 0 && q.near ? Pulse(ReturnAge(i), 1, 4, 6, 11) : 0;
            return Mathf.Max(Mathf.Max(push, shoot), Mathf.Max(kick, Mathf.Max(vent, dash)));
        }

        void SetMachine(float opened, float power, float ignite, float strike, int mode, bool live)
        {
            var x = axisL;
            var y = axisUp;
            var n = axisBack;
            Vector3 ToMount(Vector3 pt) => heart + x * pt.x + y * pt.y + n * pt.z;
            var center = heart - n * gearDepth;
            var g = gearTurn;
            PosePart(housingBone, heart, n, y);
            PosePart(wheelBone, center, n, Ax(x, y, g + Tau / 4));
            float lockNow = live ? stopLoad : 0;
            float takeUp = live ? clutch : 0;
            float progress = live ? inputSpring : 0;
            for (int j = 0; j < 2; j++)
            {
                int s = 2 * j - 1;
                float a = j == 0 ? Mathf.PI - .16f : .16f;
                var b = ToMount(FixedHub(j));
                float angle = a + Mathf.PI + 3f * (a - g) - Tau / 16f;
                var post = Ax(x, y, angle);
                PosePart(spokeBone + j, b, n, Ax(x, y, angle + Tau / 4));
                var pivot = b + n * .024f;
                var pin = pivot + post * crankRadius;
                float transverse = Vector3.Dot(post, x) * crankRadius;
                float along = Mathf.Sqrt(Mathf.Max(0, rodLength * rodLength - transverse * transverse));
                float extension = along - crankRadius * Vector3.Dot(post, y);
                var piston = pivot - y * extension;
                var link = piston - pin;
                PosePart(conRod + j, pin, n, link.normalized);
                PosePart(crossHead + j, piston, n, -y);
                var vent = PortLine(j);
                var nozzle = x * vent.x + y * vent.y + n * vent.z;
                float lift = PressureCycle(j, live);
                portLift[j] = lift;
                var seat = ToMount(ExhaustSeat(j));
                var spoolEnd = seat + nozzle * (.061f + .024f * lift);
                PosePart(spool + j, spoolEnd, nozzle, y);
                valvePorts[j] = spoolEnd + nozzle * .009f;
                ventAxes[j] = nozzle;
                var jaw = Ax(x, y, s > 0 ? 1.18f : 1.18f + Mathf.PI);
                PosePart(keeper + j, center + n * (.027f - .0087f * lockNow), n, Vector3.Cross(n, jaw));
                Jewel(valvePorts[j], j == 0 ? ice : hotWire, .083f, (.31f + .235f * lift) * power, .29f);
            }

            for (int z = 0; z < 6; z++)
            {
                float alpha = g + z * Tau / 6;
                var ray = Ax(x, y, alpha);
                var t = center + ray * .182f + n * .013f;
                Rail(t, t + ray * .0115f, hotWire, .0108f, power * .64f);
            }

            // A different mechanical stop for each weapon. Journal angles are measured
            // in the knight's back frame and remain independent of the camera.
            float StopAngle(int i)
            {
                if (i < 0)
                    return 1.098f + .23f * Mathf.Sin(g * 1.52f - .29f);
                int tool = banks[i].kind;
                return (tool == 0 ? 1.279f : tool == 1 ? .645f : 1.747f) + (i % 2 == 0 ? .055f : -.055f);
            }

            float unloaded = 1.098f + .23f * Mathf.Sin(g * 1.52f - .29f);
            float target = unloaded;
            float needleTravel = 0;
            if (live)
            {
                int i = driveIndex;
                var t = nowTick - banks[i].launch;
                float roll = Ramp(progress, .038f, .978f);
                target = Mathf.Lerp(StopAngle(i - 1), StopAngle(i), roll);
                needleTravel = Ramp(progress, 0, .985f) * (1 - Ramp(t, 1, 8));
                if (i > 0)
                    needleTravel = Mathf.Max(needleTravel, 1 - Ramp(nowTick - banks[i - 1].launch, 1, 8));
            }

            var east = Ax(x, y, -mainBearing);
            var north = Ax(x, y, Tau / 4 - mainBearing);
            outerTurn = .49f + g * .505f + .167f * opened - .033f * takeUp + .123f * (1 - opened) * Mathf.Sin(g * 1.36f + .46f);
            innerTurn = Mathf.Lerp(unloaded, target, opened) - .052f * takeUp;
            orbTurn = .72f - g * .94f + .052f * takeUp;
            var u = Ax(east, n, outerTurn);
            var v = north;
            var w = Vector3.Cross(u, v);
            var d = Ax(v, w, innerTurn);
            var h = Vector3.Cross(u, d);
            var lon = Ax(u, h, orbTurn);
            var pole = Vector3.Cross(lon, d);
            var hand = Ax(v, u, .410f + .729f * needleTravel);
            PosePart(yoke, heart, w, v);
            PosePart(cradle, heart, h, d);
            PosePart(globe, heart, pole, d);
            PosePart(needle, heart, w, hand);
            ShowCurrent(heart, u, v, w, d, h, lon, pole, hand, opened, power, ignite, strike, mode, live);
        }

        void ShowCurrent(Vector3 p, Vector3 u, Vector3 v, Vector3 w, Vector3 d, Vector3 h, Vector3 lon, Vector3 pole, Vector3 hand, float opened, float power, float ignite, float strike, int mode, bool live)
        {
            float loaded = live ? beamPhase : 0;
            float cool = live ? 1 - Ramp(nowTick - banks[driveIndex].launch, 1, 6) : 1;
            for (int j = 0; j < 3; j++)
            {
                float start = Tau * .25f - j * Tau / 3;
                float advance = C(3 * loaded - j);
                var hue = j == 2 ? hotWire : volt;
                if (advance > .003f)
                    Lens(p, u, v, start, -1.92f * advance, meridianR + .003f, .016f, hue, power * .72f * cool, 15);
                Lens(p, u, d, j * Tau / 3 + .32f, 1.42f, shaftR + .0026f, .011f, j == 1 ? amber : ice, .495f * power, 10);
            }

            if (power > .01f)
                Jewel(p + hand * .162f, ice, .10f, power * (.78f + .24f * ignite) * cool, .38f);
            float alive = 1f - power;
            float breath = .5f + .5f * Mathf.Sin(gearTurn * 3.05f - .4f);
            int handoff = live ? driveIndex : -1;
            float ts = live ? nowTick - banks[handoff].launch : 99;
            float age = live ? nowTick - banks[handoff].hit : 99;
            float previous = handoff > 0 ? nowTick - banks[handoff - 1].hit : 99;
            float leak = 1 - Ramp(previous, -2, 6);
            float load = Ramp(loaded, .022f, .788f) * (1 - Ramp(age, -2.8f, 6.9f));
            int select = leak > load ? handoff - 1 : handoff;
            float colorAge = Mathf.Max(load, leak);
            float shine = Pulse(ts, -7, 0, .74f, 5.3f);
            var pigment = Signature(select);
            var idleHue = new Color(.037f, .415f, 1f);
            var pigmentLit = Color.Lerp(idleHue, pigment, colorAge);
            float photons = power * (.97f - .22f * strike) + .13f;
            var shell = Color.Lerp(new Color(.024f, .266f, .359f), pigment * .54f, colorAge);
            shell.a = 1;
            var em = Color.Lerp(new Color(.006f, .174f, .302f) * (.49f + photons * .834f + .31f * ignite + alive * (.364f + .093f * breath)), pigment * (.284f + .108f * loaded + .212f * shine), colorAge);
            em.a = 1;
            iris.SetColor(ShellColor, shell);
            iris.SetColor(CoreColor, em);
            casing.SetPropertyBlock(iris, 3);
            var spot = p + (eye * .93f + v * .243f - u * .084f).normalized * (globeR + .0022f);
            float lightScale = .85f + .15f * opened;
            float pearl = lightScale * (.148f + photons * (.6f + .31f * ignite) + alive * (.298f + .051f * breath));
            var pearlColor = Color.Lerp(ice, Color.Lerp(pigment, new Color(1f, .92f, .75f), .22f), colorAge);
            Jewel(p + eye * (globeR + .001f), pigmentLit, .198f, pearl, .20f);
            Jewel(spot, pearlColor, .093f, lightScale * (.342f + photons * .79f + ignite * .59f + alive * (.392f + .092f * breath)), .38f);
            for (int j = 0; j < 3; j++)
            {
                float a = -gearTurn * 1.36f + j * Tau / 3;
                Lens(p, lon, d, a, 1.64f, globeR + .005f, .013f, Color.Lerp(ice, pigment, colorAge * .87f), power * .61f, 10);
            }

            float amberBed = (.648f + .154f * breath) * (.24f + .76f * alive);
            // The amber dots sit in the brass trunnions. Depth testing is inherited from
            // the same glass pass as the dial. The far trunnion travels behind the globe.
            var hubLeft = p - u * .2025f;
            var hubRight = p + u * .2025f;
            for (int k = 0; k < 2; k++)
            {
                var pt = k == 0 ? hubLeft : hubRight;
                Jewel(pt, new Color(1f, .355f, .032f), .083f, amberBed * .75f, .025f);
                Jewel(pt, new Color(1f, .628f, .153f), .042f, amberBed * 1.16f, .046f);
            }
        }

        void DrawDial(float u, float level, float flight, float lockAt, float radiant, float charge, int style)
        {
            BeginDraw();
            bool live = Active && driveIndex >= 0 && driveIndex < banks.Count;
            // A rigid socket on Spine2. Screen center, camera basis and the head silhouette
            // never participate in the mount transform. Only the three internal races rotate.
            axisBack = -upperBody.forward;
            axisL = -upperBody.right;
            axisUp = upperBody.up;
            spineLock = upperBody.position - axisUp * .042f + axisBack * .102f;
            heart = spineLock + axisBack * .243f;
            float k = live ? flywheelValue : 0;
            if (!live)
            {
                gearTurn = spinAt;
                stopLoad = 0;
                traveller = 0;
                clutch = 0;
            }

            // The armillary is a rigid assembly. Only the bearings, crank, catches and pistons move.
            var seat = heart - axisBack * gearDepth;
            SetMachine(k, level, lockAt, radiant, style, live);
            if (live)
            {
                PressurePorts(level, flight);
                if (level > .012f)
                {
                    var a = rShoulder.position;
                    var b = lShoulder.position;
                    var key = seat + axisBack * .032f;
                    WireUp(key, a, rElbow.position, bladeHand.position, charge, level * (style == 0 ? 1.1f : .69f), style);
                    WireUp(key, b, lElbow.position, brace.position, charge, level * (style == 0 ? .24f : .91f), style);
                    Conduct(style, level, charge, lockAt, radiant);
                    Actuator(rShoulder, rElbow, bladeHand, charge, level * (style == 2 ? .48f : .69f), radiant);
                    Actuator(lShoulder, lElbow, brace, charge, level * (style == 0 ? .37f : .87f), radiant);
                    EnergyPath(key, style, charge, level * surge);
                    FaceLines(charge, level, lockAt, style);
                }
            }

            EndDraw();
        }
    }
}
