using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A small flock of sanderlings working the swash (plan 23): they run landward ahead of the water, follow it out behind,
    /// probe the wet sand as it drains, and fly off when something comes close. Pure: no scene objects, its own
    /// <see cref="System.Random"/>, and the front arrives as a delegate (x to the z where the water tops the sand now).
    /// Positions are on the flat: y is 0 on the ground (the component lays the bird on the sand) and the height above the sand in flight.
    /// Heading is in degrees, 0 toward +z (the sea), 90 toward +x.
    /// </summary>
    public sealed class FlockLogic
    {
        public const float RunSpeed = 1.6f, FollowSpeed = 0.9f, MinGap = 0.05f, MaxGap = 0.45f, Separation = 0.14f;
        public const float ProbeChancePerSecond = 0.6f, MinProbe = 0.4f, MaxProbe = 1.2f, StrideMetres = 0.06f;
        public const float ScareRadius = 2.5f, FlySpeed = 6f, MinAway = 60f, MaxAway = 150f, GoneBeyondX = 12f, HalfRangeX = 4f;

        public enum Act { Run, Probe, Fly, Away, Gone }

        public struct Bird
        {
            public Vector3 Position;
            public float HeadingDeg, Gap, LegPhase, WingPhase, ProbeLeft, AwaySeconds, Bob;
            public Act Act;
        }

        // Where a settled bird sits: never closer than this to the front's edge when it lands or is placed.
        const float NearestGap = 0.12f;
        const float MaxDt = 0.05f, WanderSpeed = 0.05f, PushSpeed = 0.5f, ClimbSpeed = 3f, WingHz = 12f;
        const float MinFlyHeight = 0.6f, MaxFlyHeight = 1.2f, MinReturnHeight = 0.3f, MaxReturnHeight = 0.6f;
        const float GlideMetres = 3f, FollowTolerance = 0.08f, LandwardCatchUp = 0.2f, SpreadX = 0.8f;
        const int BobPeaks = 3;
        /// <summary>A step shorter than this is a bird standing: heading and legs stay put.</summary>
        public const float IdleStep = 2e-3f;
        const float RushLookAhead = 0.4f, HardMargin = 0.025f;

        readonly System.Random rng;
        readonly float centreX;
        readonly Func<float, float> frontZ;
        readonly List<Bird> birds;
        // Per-bird state that is not part of the public picture.
        readonly float[] wanderVx, prevFront, probeTotal, flyHeight, landX, side;
        readonly bool[] returning, fleeing;
        bool leaving;

        public IReadOnlyList<Bird> Birds => birds;

        public FlockLogic(int seed, int count, float centreX, Func<float, float> frontZ)
        {
            rng = new System.Random(seed);
            this.centreX = centreX;
            this.frontZ = frontZ;
            count = Mathf.Max(0, count);
            birds = new List<Bird>(count);
            wanderVx = new float[count]; prevFront = new float[count]; probeTotal = new float[count];
            flyHeight = new float[count]; landX = new float[count]; side = new float[count];
            returning = new bool[count]; fleeing = new bool[count];
            for (int i = 0; i < count; i++)
            {
                // One bird per slice of the ±0.8 m stretch, jittered inside its slice, so none starts on another.
                float slice = 2f * SpreadX / count;
                float x = centreX - SpreadX + slice * (i + 0.15f + 0.7f * Next());
                float gap = Range(NearestGap, MaxGap);
                float front = frontZ(x);
                prevFront[i] = front;
                birds.Add(new Bird
                {
                    Position = new Vector3(x, 0f, front - gap),
                    HeadingDeg = Range(-30f, 30f),
                    Gap = gap,
                    LegPhase = Range(0f, 1f),
                    Act = Act.Run,
                });
            }
        }

        float Next() => (float)rng.NextDouble();
        float Range(float a, float b) => a + (b - a) * Next();

        public void Step(float dt)
        {
            if (!(dt > 0f)) return;
            dt = Mathf.Min(dt, MaxDt);
            for (int i = 0; i < birds.Count; i++)
            {
                var b = birds[i];
                switch (b.Act)
                {
                    case Act.Run:
                    case Act.Probe: StepGround(i, ref b, dt); break;
                    case Act.Fly: StepFly(i, ref b, dt); break;
                    case Act.Away:
                        b.AwaySeconds -= dt;
                        if (b.AwaySeconds <= 0f) BeginReturn(i, ref b);
                        break;
                }
                birds[i] = b;
            }
        }

        void StepGround(int i, ref Bird b, float dt)
        {
            var old = b.Position;
            float x = old.x, z = old.z;
            float front = frontZ(x);
            // How the water moves is read at the x of the last step (prevFront was sampled there), so a shift along x on a
            // sloped front never fakes a rush or a recede.
            bool receding = front > prevFront[i] + 1e-5f;
            float rush = Mathf.Max(0f, (prevFront[i] - front) / dt);

            // Along x: a slow random walk, pushed off the neighbours, kept in the stretch.
            // A bird that is probing stands still (the others give way to it).
            wanderVx[i] = Mathf.Clamp(wanderVx[i] + (Next() - 0.5f) * 0.5f * dt * 4f, -WanderSpeed, WanderSpeed);
            float dx = b.Act == Act.Probe ? 0f : wanderVx[i] * dt;
            for (int j = 0; j < birds.Count && b.Act != Act.Probe; j++)
            {
                if (j == i) continue;
                var o = birds[j];
                if (o.Act != Act.Run && o.Act != Act.Probe) continue;
                float ox = o.Position.x - x, oz = o.Position.z - z;
                if (ox * ox + oz * oz >= Separation * Separation) continue;
                // Directly in line (rare): the lower index steps left, the other right.
                float away = ox > 0f ? -1f : ox < 0f ? 1f : (i < j ? -1f : 1f);
                dx += away * PushSpeed * dt;
            }
            x = Mathf.Clamp(x + dx, centreX - HalfRangeX, centreX + HalfRangeX);
            if (x != old.x + dx) wanderVx[i] = -wanderVx[i];
            if (x != old.x) front = frontZ(x);

            // Along z: ahead of the water, or toward the target gap behind it.
            float target = front - b.Gap;
            if (b.Act == Act.Probe && z > front - MinGap - rush * RushLookAhead) EndProbe(i, ref b);
            if (b.Act == Act.Run)
            {
                // Too near the water: run landward until a clear two margins ahead of it. A rush can outpace a run,
                // so the faster the water comes, the sooner the bird goes.
                if (z > front - MinGap - rush * RushLookAhead) fleeing[i] = true;
                if (fleeing[i])
                {
                    float safe = front - 2f * MinGap;
                    z -= Mathf.Min(RunSpeed * dt, Mathf.Max(0f, z - safe) + 1e-4f);
                    if (z <= safe + 1e-4f) fleeing[i] = false;
                }
                else
                {
                    float diff = target - z;
                    float speed = diff < -LandwardCatchUp ? RunSpeed : FollowSpeed;
                    z += Mathf.Clamp(diff, -speed * dt, speed * dt);
                    if (receding && Mathf.Abs(target - z) < FollowTolerance && Next() < ProbeChancePerSecond * dt)
                    {
                        b.Act = Act.Probe;
                        probeTotal[i] = Range(MinProbe, MaxProbe);
                        b.ProbeLeft = probeTotal[i];
                    }
                }
            }
            if (b.Act == Act.Probe)
            {
                b.ProbeLeft -= dt;
                if (b.ProbeLeft <= 0f) EndProbe(i, ref b);
                else
                {
                    float elapsed01 = 1f - b.ProbeLeft / probeTotal[i];
                    b.Bob = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * BobPeaks * elapsed01);
                }
            }

            // Dry feet before anything else: where a rush outruns the run (the sand's slope varies), the bird hops clear.
            z = Mathf.Min(z, front - HardMargin);
            prevFront[i] = front;
            b.Position = new Vector3(x, 0f, z);
            float step = new Vector2(x - old.x, z - old.z).magnitude;
            if (step >= IdleStep)
            {
                b.LegPhase += step / StrideMetres;
                b.HeadingDeg = Mathf.Atan2(x - old.x, z - old.z) * Mathf.Rad2Deg;
            }
        }

        void EndProbe(int i, ref Bird b)
        {
            b.Act = Act.Run;
            b.Bob = 0f;
            b.ProbeLeft = 0f;
        }

        void StepFly(int i, ref Bird b, float dt)
        {
            b.WingPhase += WingHz * dt;
            var p = b.Position;
            if (!returning[i])
            {
                p.x += side[i] * FlySpeed * dt;
                p.y = Mathf.Min(flyHeight[i], p.y + ClimbSpeed * dt);
                b.Position = p;
                b.HeadingDeg = side[i] > 0f ? 90f : 270f;
                if (Mathf.Abs(p.x) > GoneBeyondX)
                {
                    b.Act = leaving ? Act.Gone : Act.Away;
                    b.AwaySeconds = Range(MinAway, MaxAway);
                }
                return;
            }

            // Coming back: low, toward the landing spot, gliding down the last few metres.
            float toGo = landX[i] - p.x;
            float dir = toGo >= 0f ? 1f : -1f;
            float move = FlySpeed * dt;
            b.HeadingDeg = dir > 0f ? 90f : 270f;
            if (Mathf.Abs(toGo) <= move)
            {
                p.x = landX[i];
                float front = frontZ(p.x);
                prevFront[i] = front;
                p.y = 0f;
                p.z = front - b.Gap;
                b.Position = p;
                b.Act = Act.Run;
                returning[i] = false;
                wanderVx[i] = 0f;
                fleeing[i] = false;
                return;
            }
            p.x += dir * move;
            float left = Mathf.Abs(landX[i] - p.x);
            p.y = left < GlideMetres ? flyHeight[i] * left / GlideMetres : flyHeight[i];
            p.z = frontZ(p.x) - b.Gap;
            b.Position = p;
        }

        void BeginReturn(int i, ref Bird b)
        {
            // Back in by the side it left, low, to a spot in the stretch, at a gap from the front of this moment.
            b.Act = Act.Fly;
            returning[i] = true;
            b.Gap = Range(NearestGap, MaxGap);
            flyHeight[i] = Range(MinReturnHeight, MaxReturnHeight);
            landX[i] = centreX + Range(-0.5f, 0.5f) * HalfRangeX;
            float startX = side[i] * (GoneBeyondX + 0.5f);
            b.Position = new Vector3(startX, flyHeight[i], frontZ(startX) - b.Gap);
            b.AwaySeconds = 0f;
        }

        /// <summary>True when a bird on the ground lies within <see cref="ScareRadius"/> of <paramref name="at"/> in xz; then every grounded bird flies, away from it along x.</summary>
        public bool Scare(Vector3 at)
        {
            if (leaving) return false;
            bool near = false;
            for (int i = 0; i < birds.Count && !near; i++)
            {
                var b = birds[i];
                if (b.Act != Act.Run && b.Act != Act.Probe) continue;
                float dx = b.Position.x - at.x, dz = b.Position.z - at.z;
                near = dx * dx + dz * dz <= ScareRadius * ScareRadius;
            }
            if (!near) return false;
            for (int i = 0; i < birds.Count; i++)
            {
                var b = birds[i];
                if (b.Act != Act.Run && b.Act != Act.Probe) continue;
                TakeOff(i, ref b, b.Position.x >= at.x ? 1f : -1f);
                birds[i] = b;
            }
            return true;
        }

        void TakeOff(int i, ref Bird b, float direction)
        {
            b.Act = Act.Fly;
            b.Bob = 0f;
            b.ProbeLeft = 0f;
            returning[i] = false;
            side[i] = direction;
            flyHeight[i] = Range(MinFlyHeight, MaxFlyHeight);
        }

        /// <summary>Every bird flies and never comes back.</summary>
        public void Leave()
        {
            leaving = true;
            for (int i = 0; i < birds.Count; i++)
            {
                var b = birds[i];
                switch (b.Act)
                {
                    case Act.Run:
                    case Act.Probe:
                        TakeOff(i, ref b, b.Position.x >= centreX ? 1f : -1f);
                        break;
                    case Act.Fly when returning[i]:
                        // On its way back in: turn round and go out by the side it came by.
                        returning[i] = false;
                        side[i] = b.Position.x >= 0f ? 1f : -1f;
                        flyHeight[i] = Mathf.Max(flyHeight[i], Range(MinFlyHeight, MaxFlyHeight));
                        break;
                    case Act.Away:
                        b.Act = Act.Gone;
                        break;
                }
                birds[i] = b;
            }
        }
    }
}
