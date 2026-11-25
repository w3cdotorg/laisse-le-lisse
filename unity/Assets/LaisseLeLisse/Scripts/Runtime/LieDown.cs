using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// The eye lying on the sand to look at the sky (plan 25). The only writer of the camera while one is not sitting: it plays
    /// <see cref="LieLogic"/> (the phases), <see cref="LiePose"/> (the arc about the hips and the gaze) and <see cref="LieLook"/> (the mouse's
    /// share), and while it does it opens the eye (the volume's exposure compensation by the light's <see cref="LightState.ZenithEv"/> times how
    /// far the gaze is on the sky), pushes the depth of field's far focus out through <see cref="SeaGaze.Sky01"/> and muffles the listener. Sitting,
    /// it writes nothing at all; the frame that gets the eye back up puts the rest pose back bit for bit. It has no Update of its own: the session
    /// calls <see cref="Tick"/> once a frame. Volume writes go to the runtime profile (<c>Volume.profile</c>), never the shared asset. Every
    /// reference may be null.
    /// </summary>
    public sealed class LieDown : MonoBehaviour
    {
        public Camera Camera;
        public Volume Volume;
        public SeaGaze Gaze;
        public BeachDresser Dresser;
        /// <summary>The sun: the rest gaze turns away from it.</summary>
        public Light Sun;
        /// <summary>On the listener; off when sitting.</summary>
        public AudioLowPassFilter Muffle;

        public const float MuffleOpenHz = 22000f, MuffleLyingHz = 5200f, ReaimDegreesPerSecond = 12f, GroundClearance = 0.18f;

        readonly LieLogic logic = new LieLogic();
        readonly LieLook look = new LieLook();

        Vector3 restPos;
        Quaternion restRot = Quaternion.identity;
        float ground;
        bool bound;
        float restPitch = LiePose.RestPitch;
        bool wasSeated = true;
        Exposure exposure;
        Volume exposureFor;
        bool wrote;          // something of the eye, the volume, the gaze or the filter is ours right now: a seated component gives nothing back, having taken nothing
        float compensationWas;
        bool compensationOverrideWas, compensationKept;

        public LieLogic Logic => logic;
        public LieLook Look => look;
        public bool Seated => logic.Current == LieLogic.Phase.Sitting;
        public float RestPitch => restPitch;

        /// <summary>LiePose.Sky01 of the camera's forward elevation; 0 when seated.</summary>
        public float Sky01 { get; private set; }

        void OnDisable() => SitNow();
        void OnDestroy() => SitNow();

        /// <summary>
        /// The eye sits at once, without the way up: the rest pose back if this component had moved it, the logic and the look reset, everything
        /// given back (<see cref="Restore"/>). On disable and destroy: an eye is never left lying under a session that goes on. Seated, nothing.
        /// </summary>
        public void SitNow()
        {
            if (!wasSeated && Camera != null) Camera.transform.SetPositionAndRotation(restPos, restRot);
            logic.Reset();
            look.Reset();
            wasSeated = true;
            restPitch = LiePose.RestPitch;
            Restore();
        }

        /// <summary>The camera's pose now is the rest pose; the ground is the sand's height under it.</summary>
        public void Bind()
        {
            if (Camera == null) { bound = false; return; }
            var t = Camera.transform;
            restPos = t.position; restRot = t.rotation;
            ground = SandRelief.Height(restPos.x, restPos.z);
            bound = true;
        }

        public void Tick(float dt, Vector2 lookDelta)
        {
            logic.Tick(dt);
            bool seated = Seated;
            if (seated && wasSeated) return;   // nothing is written, ever, while sitting
            if (!bound) Bind();
            wrote = true;

            if (wasSeated)
            {
                // going down starts from sitting: the pose of this moment is the one to come back to, the rest gaze is taken at once, the look
                // starts from nothing
                Bind();
                restPitch = TargetPitch();
                look.Reset();
            }
            else if (dt > 0f) restPitch = Mathf.MoveTowards(restPitch, TargetPitch(), ReaimDegreesPerSecond * dt);
            wasSeated = false;

            if (logic.Current == LieLogic.Phase.Lying) look.Turn(lookDelta, restPitch);
            else look.Home();
            look.Tick(dt);

            float e = LiePose.Ease(logic.Down01);
            if (seated)
            {
                // the frame the logic reaches Sitting: the rest pose, exactly, and everything given back
                if (Camera != null) Camera.transform.SetPositionAndRotation(restPos, restRot);
                look.Reset();
                wasSeated = true;
                restPitch = LiePose.RestPitch;
                Restore();
                return;
            }

            if (Camera != null)
            {
                var pos = LiePose.Eye(restPos, ground, e);
                float floor = SandRelief.Height(pos.x, pos.z) + GroundClearance;
                if (e > 0f && pos.y < floor) pos.y = floor;
                var rot = LiePose.Rotation(restRot, Mathf.Clamp(restPitch + look.Pitch, LiePose.MinPitch, LiePose.MaxPitch), look.Side, e);   // the rest gaze re-aims after a turn was clamped: clamp the sum again
                Camera.transform.SetPositionAndRotation(pos, rot);
                Sky01 = LiePose.Sky01(Mathf.Asin(Mathf.Clamp(Camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg);
            }
            else Sky01 = 0f;

            WriteExposure(Dresser != null ? Dresser.Light.ZenithEv * Sky01 : 0f);
            if (Gaze != null) Gaze.Sky01 = Sky01;
            if (Dresser != null) Dresser.LookUp(Mathf.Max(Sky01, BeachDresser.MinUp));   // the clouds and the zenith's tint exist for an eye that looks up; never quite 0 while not sitting (see MinUp)
            if (Muffle != null)
            {
                Muffle.enabled = true;
                Muffle.cutoffFrequency = MuffleOpenHz * Mathf.Pow(MuffleLyingHz / MuffleOpenHz, e);
            }
        }

        /// <summary>
        /// The compensation as it was found, <see cref="SeaGaze.Sky01"/> 0 (the gaze puts the focus back on its next tick, and keeps the sea's share
        /// if rings still run), the listener's filter off. Also on disable and destroy. Does nothing when nothing was taken.
        /// </summary>
        public void Restore()
        {
            Sky01 = 0f;
            if (!wrote) return;
            wrote = false;
            if (compensationKept && exposure != null)
            {
                exposure.compensation.value = compensationWas;
                exposure.compensation.overrideState = compensationOverrideWas;
            }
            compensationKept = false;
            if (Gaze != null) Gaze.Sky01 = 0f;
            if (Dresser != null) Dresser.LookUp(0f);
            if (Muffle != null) { Muffle.enabled = false; Muffle.cutoffFrequency = MuffleOpenHz; }
        }

        float TargetPitch() => Sun != null ? LiePose.RestPitchFor(-Sun.transform.forward) : LiePose.RestPitch;

        void WriteExposure(float ev)
        {
            if (Volume == null) { exposure = null; exposureFor = null; compensationKept = false; return; }
            if (exposureFor != Volume || exposure == null)
            {
                exposureFor = Volume;
                exposure = null;
                compensationKept = false;
                var profile = Volume.profile;   // the runtime instance, not the shared asset
                if (profile != null) profile.TryGet(out exposure);
            }
            if (exposure == null) return;
            if (!compensationKept)
            {
                compensationWas = exposure.compensation.value; compensationOverrideWas = exposure.compensation.overrideState;
                compensationKept = true;
            }
            exposure.compensation.value = ev;
            exposure.compensation.overrideState = true;
        }
    }
}
