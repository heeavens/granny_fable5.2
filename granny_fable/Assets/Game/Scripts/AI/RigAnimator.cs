using UnityEngine;

namespace GlukhoyMys
{
    // Procedural humanoid motion. All deltas are authored in the character's root space
    // (X right, Y up, Z forward), so the rig's own bone axes do not matter.
    public class RigAnimator : MonoBehaviour
    {
        [Header("Bones")]
        public Transform hips;
        public Transform spine, chest, neck, head;
        public Transform upperArmL, lowerArmL, handL;
        public Transform upperArmR, lowerArmR, handR;
        public Transform upperLegL, lowerLegL, footL;
        public Transform upperLegR, lowerLegR, footR;

        [Header("Style")]
        public float hunch = 14f;
        public float armRestRoll = 34f;     // lowers A-pose arms to the sides
        public float strideWalk = 1.3f;
        public float strideRun = 2.0f;
        public float legSwing = 24f;
        public float kneeBend = 36f;
        public float armSwing = 16f;
        public float bob = 0.03f;
        public float sway = 3f;
        public float limp;                  // 0..1, drags the right leg
        public bool carryLeft;              // lantern held forward in the left hand
        public bool weaponRight;            // tool gripped in the right hand
        public float runStart = 2.2f, runFull = 3.6f;

        [Header("Inputs")]
        public float Speed;
        public float Alert;
        public bool Stunned;
        public Transform lookTarget;
        public float lookWeight;
        public bool lookAround;

        public System.Action OnFootstep;

        struct Bone
        {
            public Transform t;
            public Quaternion restLocal;
            public Quaternion restRoot;
        }

        Bone bHips, bSpine, bChest, bNeck, bHead, bUpperArmL, bLowerArmL, bHandL, bUpperArmR, bLowerArmR, bHandR,
            bUpperLegL, bLowerLegL, bFootL, bUpperLegR, bLowerLegR, bFootR;
        Vector3 hipsRestPos;
        float phase, moveWeight, runWeight, stunWeight, alertWeight, attackT = -1f, seed;
        int lastStep;
        float lookYaw, lookPitch;

        void Awake()
        {
            seed = Random.value * 50f;
            Capture(ref bHips, hips); Capture(ref bSpine, spine); Capture(ref bChest, chest); Capture(ref bNeck, neck); Capture(ref bHead, head);
            Capture(ref bUpperArmL, upperArmL); Capture(ref bLowerArmL, lowerArmL); Capture(ref bHandL, handL);
            Capture(ref bUpperArmR, upperArmR); Capture(ref bLowerArmR, lowerArmR); Capture(ref bHandR, handR);
            Capture(ref bUpperLegL, upperLegL); Capture(ref bLowerLegL, lowerLegL); Capture(ref bFootL, footL);
            Capture(ref bUpperLegR, upperLegR); Capture(ref bLowerLegR, lowerLegR); Capture(ref bFootR, footR);
            if (hips != null) hipsRestPos = hips.localPosition;
        }

        void Capture(ref Bone b, Transform t)
        {
            b.t = t;
            if (t == null) return;
            b.restLocal = t.localRotation;
            b.restRoot = Quaternion.Inverse(transform.rotation) * t.rotation;
        }

        static void Apply(in Bone b, Quaternion rootDelta)
        {
            if (b.t == null) return;
            b.t.localRotation = b.restLocal * (Quaternion.Inverse(b.restRoot) * rootDelta * b.restRoot);
        }

        static Quaternion Rot(float pitch, float yaw, float roll) =>
            Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward);

        public void TriggerAttack() => attackT = 0f;
        public bool Attacking => attackT >= 0f;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            float t = Time.time + seed;

            moveWeight = Ease.Damp(moveWeight, Speed > 0.15f ? 1f : 0f, 7f, dt);
            runWeight = Ease.Damp(runWeight, Mathf.InverseLerp(runStart, runFull, Speed), 6f, dt);
            stunWeight = Ease.Damp(stunWeight, Stunned ? 1f : 0f, 5f, dt);
            alertWeight = Ease.Damp(alertWeight, Alert, 4f, dt);
            if (attackT >= 0f)
            {
                attackT += dt / 0.7f;
                if (attackT >= 1f) attackT = -1f;
            }

            float stride = Mathf.Lerp(strideWalk, strideRun, runWeight);
            phase += Speed * dt * Mathf.PI * 2f / stride;
            int step = Mathf.FloorToInt((phase - Mathf.PI * 0.5f) / Mathf.PI);
            if (step != lastStep)
            {
                lastStep = step;
                if (Speed > 0.3f) OnFootstep?.Invoke();
            }

            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float w = moveWeight * (1f - stunWeight);
            float swing = Mathf.Lerp(legSwing, legSwing * 1.6f, runWeight) * w;
            float knee = Mathf.Lerp(kneeBend, kneeBend * 1.7f, runWeight) * w;
            float arm = Mathf.Lerp(armSwing, armSwing * 2f, runWeight) * w;

            float breathe = Mathf.Sin(t * 1.5f);
            float idleSway = Mathf.Sin(t * 0.45f);

            // Legs. Positive pitch swings a hanging limb backward.
            float thighL = -swing * s, thighR = swing * s * (1f - 0.45f * limp);
            float kneeL = 4f + knee * Mathf.Max(0f, c), kneeR = 4f + knee * Mathf.Max(0f, -c) * (1f - 0.6f * limp);
            float stunCrouch = 28f * stunWeight;
            Apply(bUpperLegL, Rot(thighL - stunCrouch - 4f * alertWeight, 0f, 0f));
            Apply(bUpperLegR, Rot(thighR - stunCrouch - 4f * alertWeight, 0f, 0f));
            Apply(bLowerLegL, Rot(kneeL + stunCrouch * 2f + 8f * alertWeight, 0f, 0f));
            Apply(bLowerLegR, Rot(kneeR + stunCrouch * 2f + 8f * alertWeight, 0f, 0f));
            Apply(bFootL, Rot(-(thighL + kneeL) * 0.35f - stunCrouch, 0f, 0f));
            Apply(bFootR, Rot(-(thighR + kneeR) * 0.35f - stunCrouch, 0f, 0f));

            // Hips: two bobs per cycle, weight shift, slight twist.
            if (bHips.t != null)
            {
                float drop = (Mathf.Lerp(bob, bob * 1.8f, runWeight) * (0.5f - 0.5f * Mathf.Cos(phase * 2f)) * w)
                             + 0.11f * stunWeight + 0.03f * alertWeight + limp * 0.02f * Mathf.Max(0f, s) * w;
                Vector3 rootOffset = new Vector3(Mathf.Sin(phase) * 0.012f * w, -drop, 0f);
                Vector3 world = transform.TransformVector(rootOffset);
                bHips.t.localPosition = hipsRestPos + (bHips.t.parent != null ? bHips.t.parent.InverseTransformVector(world) : world);
                Apply(bHips, Rot(2f * runWeight, 5f * s * w, sway * s * w + limp * 3f * s * w));
            }

            // Torso.
            float lean = hunch * 0.5f + 7f * runWeight + 6f * alertWeight + 26f * stunWeight;
            float attackLean = 0f, attackArm = 0f, attackElbow = 0f;
            if (attackT >= 0f)
            {
                float raise = Mathf.Sin(Mathf.Clamp01(attackT / 0.4f) * Mathf.PI * 0.5f);
                float strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.62f, attackT));
                float recover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, attackT));
                attackArm = Mathf.Lerp(Mathf.Lerp(0f, -165f, raise), -40f, strike) * (1f - recover);
                attackElbow = Mathf.Lerp(-70f * raise, -15f, strike) * (1f - recover);
                attackLean = (-10f * raise + 28f * strike) * (1f - recover);
            }
            Apply(bSpine, Rot(lean + breathe * 0.8f + attackLean * 0.5f, -4f * s * w, 0f));
            Apply(bChest, Rot(hunch * 0.5f + 16f * stunWeight + breathe * 1.2f + attackLean * 0.5f, -7f * s * w, stunWeight * 4f * Mathf.Sin(t * 2.3f)));

            // Head: compensate the hunch, idle drift, optional look-at.
            float wantYaw = 0f, wantPitch = 0f;
            if (lookTarget != null && lookWeight > 0.01f && bHead.t != null)
            {
                Vector3 local = transform.InverseTransformPoint(lookTarget.position) - transform.InverseTransformPoint(bHead.t.position);
                wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -65f, 65f) * lookWeight;
                wantPitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -35f, 35f) * lookWeight;
            }
            else if (lookAround)
            {
                wantYaw = Mathf.Sin(t * 1.1f) * 55f;
                wantPitch = Mathf.Sin(t * 0.7f) * 8f;
            }
            else wantYaw = idleSway * 7f * (1f - moveWeight);
            lookYaw = Ease.Damp(lookYaw, wantYaw, 5f, dt);
            lookPitch = Ease.Damp(lookPitch, wantPitch, 5f, dt);
            float headComp = -hunch * 0.45f * (1f - stunWeight);
            Apply(bNeck, Rot(headComp * 0.5f + lookPitch * 0.4f + 10f * stunWeight, lookYaw * 0.4f, 0f));
            Apply(bHead, Rot(headComp * 0.5f + lookPitch * 0.6f + 12f * stunWeight, lookYaw * 0.6f, idleSway * 2f));

            // Arms. Left roll positive / right roll negative lowers the A-pose arms.
            float armL = arm * s, armR = -arm * s;
            float elbowL = -(10f + 12f * runWeight + 8f * Mathf.Max(0f, -s) * w);
            float elbowR = -(10f + 12f * runWeight + 8f * Mathf.Max(0f, s) * w);
            float rollL = armRestRoll - 3f, rollR = -(armRestRoll - 3f);
            if (carryLeft)
            {
                armL = -52f + armL * 0.12f + breathe * 1.5f + 14f * alertWeight;
                elbowL = -48f;
                rollL = armRestRoll - 12f;
            }
            if (weaponRight)
            {
                armR = armR * 0.45f - 8f - 22f * alertWeight;
                elbowR = -28f - 35f * alertWeight;
            }
            // Stunned: both hands up to the face.
            armL = Mathf.Lerp(armL, -78f, stunWeight);
            armR = Mathf.Lerp(armR, -78f, stunWeight);
            elbowL = Mathf.Lerp(elbowL, -118f, stunWeight);
            elbowR = Mathf.Lerp(elbowR, -118f, stunWeight);
            if (attackT >= 0f)
            {
                armR = attackArm;
                elbowR = attackElbow;
            }
            Apply(bUpperArmL, Rot(armL, 0f, rollL - 10f * stunWeight));
            Apply(bUpperArmR, Rot(armR, 0f, rollR + 10f * stunWeight));
            // The elbow hinge must stay lateral after the upper arm has been rolled down.
            Apply(bLowerArmL, Quaternion.AngleAxis(elbowL, Quaternion.AngleAxis(-rollL, Vector3.forward) * Vector3.right));
            Apply(bLowerArmR, Quaternion.AngleAxis(elbowR, Quaternion.AngleAxis(-rollR, Vector3.forward) * Vector3.right));
        }
    }
}
