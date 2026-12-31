using GameLab.UI;
using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.TreantRole;

namespace OZGL4.Monsters
{
    public sealed partial class TreantGrowth
    {
        BossMatter wood;
        Vector3 origin, target, burstAt;
        float spurt, burst, soundAt, spill;
        Vector3 spillLeft, spillRight;
        bool sap, quake, piercing, plantPending;
        Vector3 leftHole, rightHole;
        MaterialPropertyBlock spurLayer;
        Material spurMaterial;
        float shieldStart, shieldImpact, catchWeight;
        Transform leftBud, rightBud;
        Vector3 shieldAt;
        internal TreantCarry Carry { get; set; }
        Camera battleLens;
        float steal;
        Vector3 grabRight, grabLeft, belowHand;
        int lastDrag = -1;
        BagItem hostage;
        ItemAppearance capturedArt;
        Vector3 Destination
        {
            get
            {
                if (recipient)
                {
                    if (recipient.TryGetComponent<TreantGrowth>(out var tree) && tree.pelvis)
                        return Vector3.Lerp(tree.pelvis.position, tree.Crown, .58f);
                    return recipient.HitPoint(recipient.transform.position + Vector3.up);
                }
                return victim ? victim.bounds.center : stage.player ? stage.player.position + Vector3.up : transform.position;
            }
        }

        Vector3 Crown => body && body.rootBone ? body.rootBone.position + Vector3.up * .629f : transform.position + Vector3.up;
        Vector3 Source => role switch
        {
            Root or Hook when leftPalm && rightPalm => Fingertips,
            Ward or Husk when (Raising || Guarding || role == Ward) && leftPalm && rightPalm => (leftPalm.position + rightPalm.position) * .5f,
            Sap when rightPalm => rightPalm.position,
            Husk => Crown,
            _ => rightPalm ? rightPalm.position : Crown
        };
        void PrepareEffects()
        {
            burst = spurt = spill = shieldImpact = shieldStart = -10;
            plantedCue = pulledCue = plantPending = false;
            covered = null;
            if (role == Sap && body)
            {
                var joints = body.bones;
                leftBud = System.Array.Find(joints, t => t && t.name == "TreantLDigit22");
                rightBud = System.Array.Find(joints, t => t && t.name == "TreantRDigit22");
            }
            if (Vines || Protector)
            {
                spurLayer = new MaterialPropertyBlock();
                spurLayer.SetFloat("_Sprout", 1f);
                spurLayer.SetVector("_Trunk", new Vector4(2.1f, 1.62f, 1.17f, .67f));
                spurLayer.SetVector("_Crest", new Vector4(3.01f, 2.22f, 1.51f, .93f));
                spurLayer.SetVector("_Tips", new Vector4(4.64f, 3.32f, 1.96f, .55f));
                spurMaterial = body.sharedMaterial;
            }
            steal = 1;
            battleLens = stage.TryGetComponent<BattleStageDirector>(out var focus) ? focus.view : null;
            hostage = null;
            catchWeight = 0;
            capturedArt = null;
            soundAt = -10;
            if (wood == null && stage.ground && stage.ground.TryGetComponent<Terrain>(out var floor) &&
                stage.TryGetComponent<BattleStageDirector>(out var director) && director.view)
                wood = new BossMatter(director.view, floor, transform, false);
        }

        void Accent(AudioClip clip, float level)
        {
            if (!clip || !stage || !stage.CombatAudio || stage.CombatAudio.HasModal) return;
            float t = Time.unscaledTime;
            if (t - soundAt < .074f) level *= .64f;
            if (Time.timeScale > 1.76f) level *= .81f;
            if (stage.CombatAudio.PlayAccent(clip, level)) soundAt = t;
        }

        void Catch(BagItem item)
        {
            if (!Vines || item == hostage) return;
            if (!TreantTurn.CanSnare(item) || !stage.EquipmentArt)
            {
                hostage = null;
                capturedArt = null;
                steal = 1;
                return;
            }
            steal = quiet ? 1 : 0;
            grabRight = rightFoot.position;
            grabLeft = leftFoot.position;
            belowHand = rightPalm ? rightPalm.position : transform.position;
            hostage = item;
            capturedArt = stage.EquipmentArt.Find(item);
        }

        void Snatch()
        {
            if (steal >= 1) return;
            float before = steal;
            const float span = 1.061f;
            steal = quiet ? 1 : Min(1, steal + Min(Time.deltaTime, 1.69f * Time.unscaledDeltaTime) / span);
            if (quiet) return;
            // 뿌리가 흙을 가르는 소리는 도입부가 길다. 세 배속에서도 손이 먼저 닫히지 않도록 맞춘다.
            float dig = role == Root ? (Time.timeScale > 1.76f ? .091f : .216f) : .314f;
            if (before < dig && steal >= dig) Accent(signature, .34f);
            if (before < .883f && steal >= .883f) Accent(clasp, .59f);
        }

        // 손끝과 가방 옆 지면을 잇는다. 손을 거두는 동안에도 땅속에 넣은 뿌리는 같은 자리에 남는다.
        internal Vector3 ReelUnder(Vector2 bagPixel, float t)
        {
            if (t < .231f) belowHand = Joined ? rightHand.Center : rightPalm.position;
            var well = belowHand;
            well.y = stage.GroundAt(well);
            if (!battleLens || t < .184f || t > .956f) return well;
            var ray = battleLens.ScreenPointToRay(bagPixel);
            if (ray.direction.y >= -.05f) return well;
            var mouth = well;
            for (int pass = 0; pass < 2; pass++)
            {
                float gap = (mouth.y - ray.origin.y) / ray.direction.y;
                if (gap < 0 || gap > battleLens.farClipPlane) return well;
                mouth = ray.GetPoint(gap);
                mouth.y = stage.GroundAt(mouth);
            }
            // 손이 닿는 자리에서 가방 쪽까지 흙이 일었다 가라앉는다. 돌아오는 길에는 같은 흙 위로 물건이 떠오른다.
            float pull = Ease(.509f, .813f, t);
            var carried = Vector3.Lerp(mouth, well, pull);
            carried.y = stage.GroundAt(carried) + .272f + .112f * Sin(PI * pull);
            if (t < .505f)
                LiftSoil(well, mouth, (t - .184f) * 4.69f, false);
            else
                LiftSoil(mouth, well, .791f * pull + 6.47f * Max(0, t - .81f), false);
            return carried;
        }

        // 잡기 원본에서 팔을 뻗었다가 들어 올리는 구간. 가지와 아이템이 실제 손바닥을 따라간다.
        void LiftItem()
        {
            if (!prepare || quiet) return;
            float fade = Ease(0, .18f, steal) * (1 - Ease(.784f, 1, steal));
            model.SamplePresentation(null, 0, 0, prepare, prepare.length * Lerp(.044f, .331f, steal), fade, Vector3.zero);
            AnchorPair(grabRight, grabLeft, fade);
        }

        Vector3 Bud(Transform hand, Transform finger) => finger
            ? Vector3.Lerp(hand.position, finger.position, .674f) : hand.position;

        // 자기 차례에는 팔의 껍질만 채운다. 방벽은 동료가 맞을 때마다 따로 꺼낸다.
        Vector3 wallOrigin;
        MonsterUnit covered;
        void RaiseWall()
        {
            if (move.RestoredBark <= 0) return;
            shell = move.RestoredBark;
            covered = null;
            shieldStart = shieldImpact = -10;
            Shift(1);
            // 수치는 팔을 모으는 시점에 적의 명패와 함께 띄운다. 전투 규칙과 재충전 값은 턴 처리기가 정한다.
            if (stage.TryGetComponent<BattleStageDirector>(out var director) && director.hud &&
                director.hud.isActiveAndEnabled && (uint)Slot < (uint)director.hud.VisibleCount)
            {
                var hud = director.hud;
                hud.Guide?.ShowCover(Slot, shell);
                // 일반 피해 숫자는 명패의 빈자리를 찾다 양옆 동료까지 넘어갈 수 있다.
                // 방어도 회복은 팔의 중심에서 올라오게 한다.
                var at = leftPalm && rightPalm ? (leftPalm.position + rightPalm.position) * .5f : Crown;
                if (!hud.Project(at, out var origin)) origin = hud.DamageOrigin(Slot);
                hud.Impact($"보호막 +{shell}", origin, new Color32(207, 238, 162, 255), quiet);
            }
            if (Hidden) return;
            // 발밑에서는 가볍게 흙만 일고, 껍질은 각각의 팔꿈치에서 손목 쪽으로 돋는다.
            var glint = new Color(.895f, .854f, .53f, .732f);
            GuardGrain(leftPalm);
            GuardGrain(rightPalm);
            void GuardGrain(Transform palm)
            {
                if (!palm || !palm.parent) return;
                var at = Vector3.Lerp(palm.parent.position, palm.position, .62f);
                Puff(motes, at, Sky, role == Husk ? .387f : .334f, glint, 5);
            }
        }

        Vector3 FootOfWall(MonsterUnit ally, out Vector3 heading)
        {
            var p = ally.transform.position;
            heading = Vector3.ProjectOnPlane(stage.player ? stage.player.position - p : transform.forward, Vector3.up).normalized;
            p += heading * .763f;
            if (battleLens)
            {
                var eye = Vector3.ProjectOnPlane(battleLens.transform.position - p, Vector3.up).normalized;
                heading = Vector3.Slerp(heading, eye, .37f);
            }
            p.y = stage.GroundAt(p);
            return p;
        }

        // 공격 시작에는 지킬 동료만 고른다. 방어도 소모, 파편과 되감기는 실제 접촉 콜백이 맡는다.
        PlayerBattlePresenter attacker;
        Vector3 anchorFoot, braceStart, guardFront, guardBase;
        float blockPhase;
        bool rooted, emerged;

        internal void ReachFor(MonsterUnit ally, PlayerBattlePresenter hero = null)
        {
            if (!HasPresenter || !isActiveAndEnabled || unit.IsDead || !ally || ally == unit ||
                quiet || wood == null || turn.Resting(Slot) || !prepare) return;
            covered = ally;
            attacker = hero;
            guardBase = FootOfWall(ally, out guardFront);
            shieldAt = guardBase + Vector3.up * 1.058f + guardFront * .13f;
            shieldStart = Time.time;
            shieldImpact = -10;
            anchorFoot = rightFoot.position;
            braceStart = leftFoot.position;
            blockPhase = 0;
            rooted = emerged = false;
        }

        bool Guarding => covered && !quiet && !unit.IsDead && !turn.Resting(Slot) &&
            (shieldImpact < shieldStart ? Time.time - shieldStart < 2.1f : Time.time - shieldImpact < .528f);

        void Cover(MonsterUnit ally)
        {
            if (quiet || wood == null) return;
            if (covered != ally || !Guarding || shieldImpact >= shieldStart && Time.time - shieldImpact > .29f)
                ReachFor(ally);
            if (!Guarding) return;
            shieldImpact = Time.time;
            blockPhase = 1;
            wood.Break(shieldAt, BossMove.Bark, .49f);
            CoverBurst(shieldAt);
        }

        const float Dig = .47f, Rise = .799f;
        void CatchBlow()
        {
            if (!Guarding) return;
            float elapsed = Time.time - shieldStart;
            float after = Time.time - shieldImpact;
            bool struck = shieldImpact >= shieldStart;
            if (!struck)
            {
                // 근접과 투사체의 준비 시간이 다르다. 같은 타격 진행도를 읽고 준비 모션이 시작되기 전의 이전 값은 버린다.
                float swing = attacker ? attacker.SwingProgress : 0;
                float anticipation = Min(.56f, elapsed / .526f);
                if (!attacker || swing <= .001f) anticipation = Min(.947f, elapsed / .569f);
                float forecast = Max(anticipation, Min(.98f, swing * 1.025f));
                // 직전 공격의 남은 진행도를 거르는 제한도 준비 동작의 속도를 따라야 한다.
                // 검이 천천히 다가오면 여전히 그 검의 진행도까지만 뿌리를 올린다.
                float limit = elapsed * stage.ActionSpeed / .33f;
                blockPhase = Max(blockPhase, Min(forecast, limit));
            }
            // 동료가 맞기 직전에 VerticalAttack의 내리찍는 구간으로 뿌리 방패를 올린다.
            float press = InverseLerp(0, Dig, blockPhase);
            float lift = struck ? InverseLerp(.044f, .528f, after) : 0;
            float phase = Lerp(.326f, .524f, press) + .018f * InverseLerp(Dig, 1, blockPhase) + lift * .369f;
            float weight = Ease(0, .148f, elapsed) * (1 - Ease(.284f, .528f, after) * (struck ? 1 : 0));
            model.SamplePresentation(null, 0, 0, prepare, prepare.length * phase, weight, Vector3.zero);
            BraceStep(weight);
        }

        // 함께 쓸 수 있는 흙길을 한 번만 그린다. 손이 놓이거나 방패가 지면 아래로 들어가면 다음 프레임에 지운다.
        void LiftSoil(Vector3 from, Vector3 to, float t, bool hard)
        {
            if (soil == null && TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.treantVfx)
                soil = new TreantGround(stage.transform, profile.treantVfx);
            if (soil == null || Hidden) return;
            lastDrag = Time.frameCount;
            soil.RootPath(battleLens, from, to, t, hard);
        }

        // 뿌리는 지면 아래로 뻗는다. 닿기 직전에는 땅이 갈라지고 굵은 마디의 등만 잠깐 솟는다.
        void CarryGuard(float after)
        {
            float run = Mathf.InverseLerp(Dig, Rise + .024f, blockPhase);
            var delta = guardBase - wallOrigin;
            var across = Vector3.Cross(Vector3.up, delta).normalized;
            float settle = Ease(.116f, .36f, after);
            if (after < .16f)
                LiftSoil(wallOrigin, guardBase, run * .83f + after * 4.09f, role == Husk);
            else if (after < .435f)
                LiftSoil(guardBase, wallOrigin, (after - .16f) * 4.983f, false);
            if (run < .04f || settle >= 1) return;
            float thickness = (role == Husk ? 1.024f : .951f) * (1 - settle);
            var stem = new Color(.21f, .119f, .056f, .097f);
            var sapLight = new Color(.86f, .694f, .208f, thickness * .713f);
            Vector3 Crest(float f)
            {
                var pos = wallOrigin + delta * f + across * (.084f * Sin(PI * f) - .043f * Sin(PI * 3 * f));
                pos.y = stage.GroundAt(pos);
                return pos;
            }
            for (int k = 0; k < 3; k++)
            {
                float a = Max(0, .321f * k - .074f), b = Min(run, .432f + k * .323f);
                float gain = thickness * Ease(.015f, .241f, b - a);
                if (gain < .038f) continue;
                var mid = Crest((a + b) * .5f);
                var start = Crest(a);
                var end = Crest(b);
                float rise = (k == 1 ? .387f : .298f) * gain;
                var bow = mid + Vector3.up * rise + across * (k == 1 ? .105f : -.074f);
                wood.Carve(start, bow, end, across, .153f * gain, .128f * gain,
                    BossMatter.Surface.Wood, k + 6.24f, stem, 8);
                // 앞마디로 옮겨가는 수액 빛은 껍질 가시가 솟자마자 가라앉는다.
                float pulse = 1 - Ease(.238f, .826f, run - a + after * 2.72f);
                if (pulse > .014f)
                {
                    var lift = Vector3.up * (.169f * gain);
                    wood.Carve(start + lift * .316f, bow + lift, end + lift * .376f, across,
                        .033f * gain * pulse, .026f * gain * pulse, BossMatter.Surface.Vein, k + 4.17f, sapLight, 8);
                }
            }
        }

        void GuardWalls()
        {
            if (!Guarding || !soles.rootSpur || !battleLens || !spurMaterial || blockPhase < Dig) return;
            if (!rooted)
            {
                rooted = true;
                wallOrigin = Source;
                wallOrigin.y = stage.GroundAt(wallOrigin);
                DisturbSoil(wallOrigin, .57f);
                wood.Break(wallOrigin, BossMove.Quake, .409f);
                Accent(heavyFall ? heavyFall : landSound, .336f);
            }
            float after = shieldImpact >= shieldStart ? Time.time - shieldImpact : 0;
            CarryGuard(after);
            if (blockPhase < Rise) return;
            if (!emerged)
            {
                emerged = true;
                DisturbSoil(guardBase, .69f);
                wood.Break(guardBase, BossMove.Roots, .36f);
            }
            float rise = Ease(Rise, .941f, blockPhase);
            float sink = Ease(.119f, .344f, after);
            float brace = rise * (1 - sink);
            if (brace < .005f) return;
            float recoil = Sin(PI * Clamp01(after / .15f));
            float height = 1.764f * brace - .153f * recoil;
            var front = guardFront;
            var tangent = Vector3.Cross(Vector3.up, front);
            var facing = Quaternion.LookRotation(front);
            var ground = guardBase - front * (.137f * recoil);
            // 뿌리가 올라오는 동안만 원래 껍질의 결을 따라 빛을 얹는다.
            float pulse = brace * (1 - Ease(.02f, .174f, after));
            spurLayer.SetVector(lightId, new Vector4(.408f * pulse, .529f * pulse, .176f * pulse, rise * .814f + .059f));
            var draw = SpurDraw();
            // 세 갈래를 겹쳐 넓게 받친다. 가로로 줄이지 않고 땅 밑에 묻힌 깊이로 높이를 맞춘다.
            for (int j = -1; j <= 1; j++)
            {
                float span = j == 0 ? 1 : j < 0 ? .904f : .86f;
                var at = ground + tangent * (.405f * j) - front * (.069f * Abs(j));
                var scale = new Vector3(1.106f, .812f, 1.2f) * span;
                at.y -= scale.y * 2.261f - height * span;
                var tilt = Quaternion.Euler(7 - 8 * recoil, j < 0 ? 181 : j * 21,
                    j == 0 ? -4 : j < 0 ? -9 : -13);
                Graphics.RenderMesh(draw, soles.rootSpur, 0, Matrix4x4.TRS(at, facing * tilt, scale));
            }
            wood.Parry(ground, front, height, brace, recoil);
        }

        RenderParams SpurDraw() => new(spurMaterial)
        {
            camera = battleLens, matProps = spurLayer, receiveShadows = true,
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, lightProbeUsage = body.lightProbeUsage
        };


        // 보스가 가방 물건을 당길 때 쓰는 각도 보정이다. 방패 앞면을 조금 남겨 두고, 보석은 원래 자세를 따른다.
        internal float ShieldRoll => hostage?.Record.category == ItemCategory.Armor ? 0.272f : 0;

        // 손바닥을 땅에 넣을 때에는 잡은 물건이 손목 바깥에 매달린다.
        internal Vector3 GripCenter(Transform palm)
        {
            var seat = BossMatter.ShieldCenter(palm);
            if (!Vines || !palm.parent || !battleLens) return seat;
            var visible = Vector3.ProjectOnPlane(battleLens.transform.position - seat, Vector3.up).normalized;
            float swing = move == null || quiet ? 0 : Ease(0, .27f, age) * Ease(length, length - .234f, age);
            var wrist = Vector3.Lerp(palm.position, palm.parent.position, .441f);
            var off = wrist + visible * .287f + Vector3.up * .104f;
            // 작은 물건은 손바닥 바로 아래, 굵은 뿌리가 갈라지는 자리에 끼운다.
            if (hostage != null && hostage.Record.category != ItemCategory.Armor)
            {
                var finger = Joined ? rightHand.Center : palm.position;
                var split = Vector3.ProjectOnPlane(battleLens.transform.right, Vector3.up).normalized;
                var span = Clamp(Vector3.Dot(finger - transform.position, split), -.974f, .974f);
                var fork = Vector3.Lerp(finger, palm.position, .118f) + visible * .252f +
                    split * (span * .146f) + Vector3.down * .254f;
                return Vector3.Lerp(fork, off, swing);
            }
            if (Joined)
            {
                var joint = rightHand.Center;
                var outside = Vector3.ProjectOnPlane(battleLens.transform.right, Vector3.up).normalized;
                var shift = outside * (Clamp(Vector3.Dot(joint - transform.position, outside), -1, 1) * 0.084f);
                seat = Vector3.Lerp(seat, joint + visible * 0.340f + shift + Vector3.down * .058f, .837f);
            }
            return Vector3.Lerp(seat + visible * .078f, off + visible * .068f, swing);
        }

        void EaseGrip()
        {
            float target = hostage != null && !unit.IsDead ? 1 : 0;
            catchWeight = MoveTowards(catchWeight, target, Time.deltaTime / (quiet ? .09f : .184f));
        }

        void Bloom()
        {
            burst = Time.time;
            burstAt = Source;
        }
        void Shed()
        {
            if (quiet) return;
            if (role == Sap)
            {
                spill = Time.time;
                spillLeft = Bud(leftPalm, leftBud) + Vector3.up * .16f;
                spillRight = Bud(rightPalm, rightBud) + Vector3.up * .18f;
            }
            if (role != Sap) wood?.Break(Source, BossMove.Sap, .31f);
        }
        void Chip()
        {
            if (!quiet) wood?.Break(Source, BossMove.Bark, .35f);
        }
        void Split()
        {
            if (quiet || wood == null) return;
            wood.Break(Source, BossMove.Pitch, .86f);
            if (role == Ward && leftPalm) wood.Break(leftPalm.position, BossMove.Bark, .53f);
            if (role == Husk) wood.Break(Crown + transform.right * .34f, BossMove.Bark, .46f);
        }
        void Cast(bool heal)
        {
            sap = heal;
            quake = Footfall;
            origin = role == Sap ? heal ? Bud(rightPalm, rightBud) + Vector3.up * .168f : Pod : Source;
            target = Destination;
            spurt = Time.time - Max(0, age - windTime * length);
            if (quake)
            {
                origin = rightFoot.position;
                origin.y = stage.GroundAt(origin);
                if (quiet) return;
                wood?.Break(origin, BossMove.Quake, .898f);
                DisturbSoil(origin + direction * .24f, .854f);
                Puff(ripple, origin + Vector3.up * .057f, Quaternion.identity, 1.127f,
                    new Color(.94f, .79f, .54f, .57f), 1);
            }
            if (Vines && !quiet)
            {
                piercing = move.Action.key == MonsterActionKey.HeavyAttack;
                plantPending = true;
            }
        }

        // 손가락을 이번 프레임의 땅에 고정한 뒤에만 출발점을 읽는다.
        void PlantRoots()
        {
            plantPending = false;
            if (Hidden) return;
            Vector3 Socket(SkinnedMeshRenderer hand, float side)
            {
                var p = !Joined || !rootedInSoil ? origin :
                    hand.transform.TransformPoint(new Vector3(.034f * side, 0, role == Hook ? .428f : .351f));
                p.y = stage.GroundAt(p);
                return p;
            }
            leftHole = Socket(leftRoots, -1);
            rightHole = Socket(rightRoots, 1);
            origin = (leftHole + rightHole) * .5f;
            origin.y = stage.GroundAt(origin);
            DisturbSoil(leftHole, piercing ? .786f : .647f);
            if ((leftHole - rightHole).sqrMagnitude > .114f)
                DisturbSoil(rightHole, piercing ? .743f : .615f);
            wood?.Break(origin, BossMove.Roots, .51f);
        }

        float SoilPhase
        {
            get
            {
                float flight = Max(.045f, (contactTime - windTime) * length);
                // 반격 정지 중에도 땅속 뿌리와 팔이 서로 앞서 가지 않는다.
                if (Vines) return move != null && prepared ? (age - windTime * length) / flight : -1;
                return (Time.time - spurt) / flight;
            }
        }

        Vector3 Pod => (leftPalm.position + rightPalm.position) * .5f + Vector3.up * .16f;

        bool Sweeping => role == Edge && offhand && action == offhand;

        // 원본 클립에서 실제로 지나간 손날의 위치만 기록한다. 멈춤이나 화면 전환으로 건너뛴 구간은 잇지 않는다.
        struct Stroke { public Vector3 tip; public float stamp; }
        Stroke[] stroke;
        int strokes;

        Vector3 BladeEdge()
        {
            Vector3 hand = rightPalm.position;
            if (fractureRig == null || soles.scales is not { Length: 10 }) return hand;
            // 둘째 턴 오른팔의 파편 위치를 쓴다. 손목 안쪽보다 끝을 따라가는 부분에 더 무게를 둔다.
            Vector3 edge = Vector3.zero;
            float sum = 0;
            for (int i = 0; i < soles.scales.Length; i += 2)
            {
                ref readonly var chip = ref soles.scales[i];
                if ((uint)chip.joint >= fractureRig.Length || !fractureRig[chip.joint]) continue;
                var joint = fractureRig[chip.joint];
                var p = joint.TransformPoint(Vector3.Lerp(chip.half, chip.full, .1f));
                float w = 1 / (.1f + (p - hand).sqrMagnitude);
                edge += (p + joint.rotation * chip.normal * .084f) * w;
                sum += w;
            }
            return sum > 0 ? edge / sum : hand;
        }

        Vector3 AtBlade(float when)
        {
            for (int i = strokes - 1; i > 0; i--)
            {
                ref readonly var a = ref stroke[i - 1];
                if (a.stamp > when) continue;
                ref readonly var b = ref stroke[i];
                return Vector3.Lerp(a.tip, b.tip, InverseLerp(a.stamp, b.stamp, when));
            }
            return stroke[0].tip;
        }

        void SweepLight(float t)
        {
            if (t < -.176f || t > .159f || !rightPalm) { strokes = 0; return; }
            stroke ??= new Stroke[26];
            if (strokes > 0 && (t < stroke[strokes - 1].stamp || t - stroke[strokes - 1].stamp > .102f))
                strokes = 0;
            if (t < .075f && (strokes == 0 || t - stroke[strokes - 1].stamp > .004f))
            {
                if (strokes == stroke.Length)
                    System.Array.Copy(stroke, 1, stroke, 0, --strokes);
                stroke[strokes++] = new Stroke { tip = BladeEdge(), stamp = t };
            }
            if (strokes < 2) return;
            float head = stroke[strokes - 1].stamp;
            float tail = Max(t - .092f, stroke[0].stamp);
            if (tail >= head) return;
            var start = AtBlade(tail);
            var end = AtBlade(head);
            var bow = 2 * AtBlade(.5f * (head + tail)) - .5f * (start + end);
            float light = Ease(-.15f, -.053f, t) * (1 - Ease(.044f, .139f, t));
            light *= Ease(.155f, .84f, Vector3.Distance(start, end));
            if (light < .045f) return;
            var sight = -battleLens.transform.forward;
            var rim = Vector3.Cross(sight, end - start).normalized;
            // 탄 껍질 사이의 좁은 불길 하나와 떨어져 나오는 짧은 불티.
            var tint = new Color(.548f, .067f, .006f, light * .89f);
            wood.Carve(start, bow, end, rim, .053f * light, .018f * light, BossMatter.Surface.Fire, 1.75f, tint, 11);
            var strokeEnd = AtBlade(Mathf.Lerp(tail, head, .84f));
            wood.Carve(start + rim * .153f, bow + rim * .083f, strokeEnd, rim, .016f * light, .009f * light,
                BossMatter.Surface.Vein, 4.72f, new Color(2.39f, .398f, .038f, light), 7);
            wood.AmberFlecks(AtBlade(.52f * tail + .48f * head), .434f, .98f * light);
        }

        void HitTrail()
        {
            if (move == null || !Drives || !battleLens || !move.Strike) { strokes = 0; return; }
            float t = age - contactTime * length;
            if (Sweeping)
            {
                SweepLight(t);
                return;
            }
            if (!impact || t > .332f || move.Action.key != MonsterActionKey.HeavyAttack) return;
            var ground = target;
            ground.y = stage.GroundAt(ground);
            var side = Vector3.Cross(Vector3.up, direction);
            if (role == Edge)
            {
                // 양손 내려찍기는 충격점 양쪽으로 자갈이 튄다. 완전히 막으면 방패 앞에서 흙만 일어난다.
                float gain = move.FullyBlocked ? .54f : .88f;
                for (int i = -1; i <= 1; i += 2)
                {
                    var axis = side * i + direction * (move.FullyBlocked ? -.256f : .23f);
                    var foot = ground - direction * .311f;
                    wood.Windblown(foot, foot + axis * 1.04f, .28f + t * 4.29f, gain, .367f);
                }
            }
            else if (role == Knuckle && !move.FullyBlocked)
                wood.Windblown(ground - direction * .348f, ground + direction * .884f, .266f + t * 4.33f, .77f, .251f);
        }

        void Land(bool heal, bool big)
        {
            target = Destination;
            StrikeBurst(heal, big);
            if (!heal && move.Fracture == 0)
            {
                if (role == Sap && rind is { Length: > 0 }) Accent(rind[touch++ % rind.Length], .36f);
                else if (Footfall) Accent(crackSound, .17f);
                else if (role is Ward or Edge or Knuckle && !big) Accent(signature, role == Ward ? .56f : .36f);
                else if (role == Edge && big) Accent(Sweeping ? signature : landSound, Sweeping ? .452f : .503f);
                else if (role == Husk && big) Accent(heavyFall, .528f);
                else Accent(landSound, thornCue ? .418f : big ? .46f : .28f);
            }
            if (quiet || wood == null) return;
            wood.Break(target, heal ? BossMove.Sap : Footfall ? BossMove.Quake : Vines ? BossMove.Roots :
                big || role == Ward ? BossMove.Bark : BossMove.Roots,
                Footfall ? .739f : Vines ? (big ? .744f : .542f) : heal ? .42f : big ? .61f : .37f);
            if (CloseStrike && big && !Sweeping)
            {
                var floor = target;
                floor.y = stage.GroundAt(target) + .04f;
                wood.Break(floor - direction * .29f, BossMove.Quake, role == Edge ? .79f : .51f);
            }
        }

        // 굵은 뿌리는 캐릭터 뒤로 치솟고 잔뿌리만 앞으로 나온다.
        // 땅속에 묻힌 길이를 바꾸므로 옹이와 나뭇결은 뻗을 때도 같은 크기다.
        void Erupt(float t)
        {
            wood.Burrow(origin, target, t, piercing);
            TraceSoil(t);
            if (t < .596f || t >= RootReturn || !soles || !soles.rootSpur || !battleLens || !spurMaterial) return;
            var away = Vector3.ProjectOnPlane(battleLens.transform.forward, Vector3.up).normalized;
            var across = Vector3.Cross(Vector3.up, away);
            var aspect = Quaternion.LookRotation(away, Vector3.up);
            // 나무의 손과 같은 결이 찌르는 순간에만 뿌리 끝을 따라간다.
            bool thorn = role == Hook;
            float flash = Ease(.627f, .955f, t) * (1 - Ease(1.097f, 1.661f, t));
            var hue = thorn ? new Vector4(.278f, .464f, .131f, 0) : new Vector4(.114f, .302f, .186f, 0);
            var tint = hue * (flash * (piercing ? 1.54f : 1.245f));
            tint.w = Lerp(.374f, .963f, Ease(.773f, 1.26f, t));
            spurLayer.SetVector(lightId, tint);
            var draw = SpurDraw();
            float size = (piercing ? 1.181f : .917f) * (thorn ? 1.047f : 1);
            void Thrust(float u, float x, float z, float yaw, float tilt, float height)
            {
                float lift = Ease(.606f, 1.047f, u);
                float sink = Ease(RootSink, RootBuried, u);
                float length = size * height;
                float exposed = lift - sink;
                if (exposed < .009f) return;
                // 끝만 몸 쪽으로 파고들고 밑동은 발밑에 남는다.
                var center = target + across * x + away * z;
                center.y = stage.GroundAt(center) - (1 - exposed) * (length * 2.384f);
                float curl = thorn ? Sign(x) * 9.3f * (1 - Ease(.73f, 1.132f, u)) : 0;
                float stop = Sin(PI * InverseLerp(.973f, 1.303f, u)) * 2.35f;
                var twist = Quaternion.Euler(0, yaw + (1 - lift) * 12, tilt + curl + stop + 3.7f * sink);
                var scale = (thorn ? new Vector3(.851f, 1, .931f) : Vector3.one) * (length * (1 + .026f * Sin(lift * PI)));
                Graphics.RenderMesh(draw, soles.rootSpur, 0, Matrix4x4.TRS(center, aspect * twist, scale));
            }
            if (thorn)
            {
                // 같은 뿌리의 휘어진 두 끝이 양옆에서 안쪽을 향한다. 몸을 가리지 않도록 큰 두 갈래는 뒤에 둔다.
                Thrust(t, .684f, .188f, 173, 6, 1);
                Thrust(t - .055f, -.616f, .342f, -9, 7, piercing ? .835f : .667f);
                if (piercing) Thrust(t - .144f, .133f, -.359f, 136, -13, .373f);
                return;
            }
            Thrust(t, .36f, .232f, -12, 1, 1);
            Thrust(t - .067f, -.476f, .413f, 126, 11, .573f);
            if (piercing) Thrust(t - .15f, .216f, -.327f, 24, -29, .406f);
        }

        void TickEffects()
        {
            if (wood == null) return;
            bool hidden = quiet || (stage.CombatAudio && stage.CombatAudio.HasModal);
            wood.Begin(Time.time, hidden);
            if (Protector && !(stage.CombatAudio && stage.CombatAudio.HasModal)) GuardWalls();
            if (Vines && capturedArt?.model && capturedArt.modelMaterial &&
                !model.IsGroggy && !unit.IsDead && !(stage.CombatAudio && stage.CombatAudio.HasModal))
            {
                var palm = rightPalm;
                if (quiet || Carry == null || !Carry.Draw(this, hostage, capturedArt, battleLens, wood, palm, steal))
                    wood.Seized(capturedArt, palm, Ease(0, 1, catchWeight),
                        GripCenter(palm), ShieldRoll);
            }
            if (lastDrag >= 0 && lastDrag != Time.frameCount)
            {
                lastDrag = -1;
                if (!showingRoots) soil?.Clear();
            }
            if (shown > .01f && role == Sap && !model.IsGroggy && !unit.IsDead &&
                !(stage.CombatAudio && stage.CombatAudio.HasModal))
                wood.Dew(Bud(leftPalm, leftBud), Bud(rightPalm, rightBud), shown * .833f, quiet);
            if (!hidden)
            {
                HitTrail();
                float bud = Time.time - burst;
                if (bud < .43f)
                {
                    if (role == Sap)
                    {
                        // 작은 잎은 한쪽 손에서 멀리 흩어지지 않게 두 갈래의 안쪽에서 피운다.
                        wood.Buds(Bud(leftPalm, leftBud), bud / .43f, .249f);
                        wood.Buds(Bud(rightPalm, rightBud), bud / .43f, .264f);
                    }
                    else if (Protector && leftPalm && rightPalm && leftPalm.parent && rightPalm.parent)
                    {
                        float growth = bud / .43f;
                        var from = Mathf.Lerp(.228f, .906f, Ease(.02f, .871f, growth));
                        wood.Buds(Vector3.Lerp(leftPalm.parent.position, leftPalm.position, from), growth, .326f);
                        wood.Buds(Vector3.Lerp(rightPalm.parent.position, rightPalm.position, from), growth, .326f);
                    }
                    else wood.Buds(Vector3.Lerp(burstAt, Source, .7f), bud / .43f, .545f);
                }
                if (role == Sap && Time.time - spill < .83f) wood.SapSpill(spillLeft, spillRight, Time.time - spill);
                if (role == Sap && move is { Strike: true } && !prepared)
                    wood.Gather(Pod, direction, InverseLerp(.08f, windTime, age / length));
                float t = SoilPhase;
                if (!CloseStrike && t >= 0 && t < (Vines ? RootReturnEnd + .48f : 2.81f))
                {
                    if (move != null && !impact) target = Destination;
                    if (quake) TraceSoil(t);
                    else if (sap) wood.Pour(origin, target, t);
                    else if (Vines) Erupt(t);
                    else if (role == Sap) wood.Hurl(origin, target, t);
                }
            }
            wood.DrawUnderstory();
        }

        void OnDisable()
        {
            wood?.Dispose();
            wood = null;
            Unbind();
        }
    }
}
