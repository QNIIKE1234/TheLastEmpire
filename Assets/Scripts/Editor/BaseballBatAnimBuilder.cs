#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TheLastEmpire.Editor
{
    /// <summary>
    /// Builds a clean, athletic, UPPER-BODY-ONLY Baseball Batting Swing animation directly onto
    /// Assets/Resources_Addressable/Image/Animation/Chibi_Base_Rig_Melee_BaseballBat.anim
    /// using 2-bone analytic IK solved on the real Chibi_Base_Rig hierarchy with strict
    /// quaternion continuity (zero arm flips, zero hip/leg curves so locomotion stays 100% smooth).
    /// </summary>
    [InitializeOnLoad]
    public static class BaseballBatAnimBuilder
    {
        private const string RigFbxPath = "Assets/GeneratedModels/Chibi_Melee_Animations.fbx";
        private const string AnimPath = "Assets/Resources_Addressable/Image/Animation/Chibi_Base_Rig_Melee_BaseballBat.anim";
        private const string VersionPrefKey = "TLE_BaseballBatUpperBodyAnim_v1";

        private static readonly string[] UpperBodyPaths = new[]
        {
            "Chibi_Base_Rig/Root/Hips/Spine",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck/Head",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm/LeftHand",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm",
            "Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm/RightHand",
        };

        static BaseballBatAnimBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetInt(VersionPrefKey, 0) >= 1) return;
                if (BuildBaseballBatUpperBodyClip(logResult: true))
                {
                    EditorPrefs.SetInt(VersionPrefKey, 1);
                }
            };
        }

        [MenuItem("Tools/The Last Empire/Rebuild Upper-Body Baseball Bat Swing Animation")]
        public static void RebuildFromMenu()
        {
            if (BuildBaseballBatUpperBodyClip(logResult: true))
            {
                EditorPrefs.SetInt(VersionPrefKey, 1);
            }
        }

        public static bool BuildBaseballBatUpperBodyClip(bool logResult)
        {
            GameObject rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RigFbxPath);
            if (rigAsset == null)
            {
                if (logResult) Debug.LogWarning($"[BaseballBatAnimBuilder] Rig FBX not found at {RigFbxPath}");
                return false;
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimPath);
            bool createdNew = false;
            if (clip == null)
            {
                clip = new AnimationClip { name = "Chibi_Base_Rig_Melee_BaseballBat" };
                createdNew = true;
            }

            GameObject tempRig = (GameObject)PrefabUtility.InstantiatePrefab(rigAsset);
            tempRig.hideFlags = HideFlags.HideAndDontSave;
            tempRig.transform.position = Vector3.zero;
            tempRig.transform.rotation = Quaternion.identity;
            tempRig.transform.localScale = Vector3.one;

            try
            {
                Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
                Dictionary<string, Quaternion> restLocalRots = new Dictionary<string, Quaternion>();

                foreach (string path in UpperBodyPaths)
                {
                    Transform t = tempRig.transform.Find(path);
                    if (t == null)
                    {
                        if (logResult) Debug.LogWarning($"[BaseballBatAnimBuilder] Missing bone '{path}' on {RigFbxPath}");
                        return false;
                    }
                    bones[path] = t;
                    restLocalRots[path] = t.localRotation;
                }

                Transform spine = bones["Chibi_Base_Rig/Root/Hips/Spine"];
                Transform chest = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest"];
                Transform neck = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck"];
                Transform head = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck/Head"];

                Transform rShoulder = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder"];
                Transform rUpper = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm"];
                Transform rLower = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm"];
                Transform rHand = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm/RightHand"];

                Transform lShoulder = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder"];
                Transform lUpper = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm"];
                Transform lLower = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm"];
                Transform lHand = bones["Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm/LeftHand"];

                // Measure actual rig forward/right/up and arm segment lengths in world space
                float rLen1 = Vector3.Distance(rUpper.position, rLower.position);
                float rLen2 = Vector3.Distance(rLower.position, rHand.position);
                float lLen1 = Vector3.Distance(lUpper.position, lLower.position);
                float lLen2 = Vector3.Distance(lLower.position, lHand.position);
                float chestY = chest.position.y;
                float shoulderY = rUpper.position.y;
                float maxReachR = (rLen1 + rLen2) * 0.96f;
                float maxReachL = (lLen1 + lLen2) * 0.96f;

                // Determine rig facing direction (+Z vs -Z) from Head/Hips/Shoulders:
                // RightUpperArm is at +X (right side) when character faces +Z
                float rightSign = Mathf.Sign(rUpper.position.x);
                if (Mathf.Abs(rightSign) < 0.01f) rightSign = 1f;
                Vector3 rigRight = new Vector3(rightSign, 0f, 0f);
                Vector3 rigForward = Vector3.Cross(Vector3.up, rigRight).normalized; // +Z if right is +X

                // Prepare curves for each upper-body bone (x, y, z, w)
                var curveMap = new Dictionary<string, AnimationCurve[]>();
                var prevQuat = new Dictionary<string, Quaternion>();
                foreach (string path in UpperBodyPaths)
                {
                    curveMap[path] = new[]
                    {
                        new AnimationCurve(),
                        new AnimationCurve(),
                        new AnimationCurve(),
                        new AnimationCurve(),
                    };
                }

                // 25 keyframes over 0.60s (at state speed 1.35 -> ~0.44s crisp athletic baseball swing!)
                const int frameCount = 25;
                const float totalDuration = 0.60f;

                for (int f = 0; f < frameCount; f++)
                {
                    float u = f / (float)(frameCount - 1);
                    float time = u * totalDuration;

                    // Swing phase curve s in [-1..+1]:
                    // 0.00 -> 0.25 : Coil back to right shoulder (s: 0 -> -1)
                    // 0.25 -> 0.52 : Explosive level baseball bat drive (s: -1 -> +1)
                    // 0.52 -> 0.68 : Follow-through hold over left shoulder (s: +1 -> +0.92)
                    // 0.68 -> 1.00 : Smooth recovery back to ready stance (s: +0.92 -> 0)
                    float s;
                    float poseBlend; // 0 = ready stance, 1 = full swing engagement
                    if (u <= 0.25f)
                    {
                        float t = Smooth(u / 0.25f);
                        s = -t;
                        poseBlend = Smooth(Mathf.Clamp01(u / 0.14f));
                    }
                    else if (u <= 0.52f)
                    {
                        float t = (u - 0.25f) / 0.27f;
                        // Snappy acceleration through impact (cubic ease-in-out)
                        float snap = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                        s = Mathf.Lerp(-1f, 1f, snap);
                        poseBlend = 1f;
                    }
                    else if (u <= 0.68f)
                    {
                        float t = Smooth((u - 0.52f) / 0.16f);
                        s = Mathf.Lerp(1f, 0.90f, t);
                        poseBlend = 1f;
                    }
                    else
                    {
                        float t = Smooth((u - 0.68f) / 0.32f);
                        s = Mathf.Lerp(0.90f, 0f, t);
                        poseBlend = 1f - t;
                    }

                    // Reset all upper-body bones to rest before posing
                    foreach (string path in UpperBodyPaths)
                    {
                        bones[path].localRotation = restLocalRots[path];
                    }

                    // 1. Torso Coil & Whip (Baseball Batter Rotation: Wind Right -> Snap Left!)
                    // Positive yaw rotates Right->Back in Unity when facing +Z
                    float yawSign = rightSign; // +1 when facing +Z
                    float spineYaw = -20f * s * yawSign;
                    float chestYaw = -28f * s * yawSign;
                    float spinePitch = 5f * poseBlend + 5f * Mathf.Max(0f, s);
                    float chestPitch = 4f * poseBlend + 6f * Mathf.Max(0f, s);
                    float chestRoll = -6f * s * yawSign;

                    spine.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine"] * Quaternion.Euler(spinePitch, spineYaw, 0f);
                    chest.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine/Chest"] * Quaternion.Euler(chestPitch, chestYaw, chestRoll);
                    neck.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck"];
                    // Keep head looking straight forward at target while shoulders whip underneath!
                    head.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine/Chest/Neck/Head"] *
                                         Quaternion.Euler(-7f * poseBlend, -(spineYaw + chestYaw) * 0.85f, 0f);

                    // 2. Compute Athletic Two-Handed Baseball Swing Arc for Right Hand & Left Hand
                    // Angle sweeps from right-rear (+72°) -> straight front (0°) -> left-rear (-78°)
                    float swingAngleDeg = Mathf.Lerp(74f, -80f, (s + 1f) * 0.5f);
                    float swingRad = swingAngleDeg * Mathf.Deg2Rad;

                    // Keep radius comfortably inside chibi arm length so elbows stay bent & natural (ZERO chopstick arms!)
                    float arcRadius = Mathf.Min(maxReachR * 0.84f, 0.34f);
                    // Extend slightly more right at the strike-zone contact (s ~ 0)
                    float contactExtend = 1f + 0.10f * (1f - Mathf.Abs(s));
                    float rDist = arcRadius * contactExtend;

                    Vector3 torsoCenter = new Vector3(0f, shoulderY - 0.04f, 0f);
                    // Right-handed baseball batter height: cocked high by right shoulder -> level through strike zone -> high follow-through over left shoulder
                    float batHeightOffset = 0.08f * Mathf.Abs(s) - 0.04f * (1f - Mathf.Abs(s));
                    Vector3 swingHandPos = torsoCenter
                        + rigRight * (Mathf.Sin(swingRad) * rDist)
                        + rigForward * (Mathf.Cos(swingRad) * rDist + 0.08f)
                        + Vector3.up * batHeightOffset;

                    // Ready stance hand position (bat held casually ready on right side)
                    Vector3 readyRightHand = torsoCenter + rigRight * 0.24f + rigForward * 0.16f - Vector3.up * 0.08f;
                    Vector3 readyLeftHand = torsoCenter - rigRight * 0.22f + rigForward * 0.14f - Vector3.up * 0.10f;

                    Vector3 targetRightHand = Vector3.Lerp(readyRightHand, swingHandPos, poseBlend);

                    // Left hand meets right hand on the lower bat grip during the swing (offset slightly inward/down so hands never collide)
                    Vector3 gripDir = (torsoCenter - swingHandPos).normalized;
                    Vector3 swingLeftHand = swingHandPos + gripDir * 0.055f - Vector3.up * 0.045f;
                    // Clamp left hand comfortably within left arm reach so it never flips across the torso
                    Vector3 fromLShoulder = swingLeftHand - lUpper.position;
                    if (fromLShoulder.magnitude > maxReachL * 0.90f)
                    {
                        swingLeftHand = lUpper.position + fromLShoulder.normalized * (maxReachL * 0.90f);
                    }
                    Vector3 targetLeftHand = Vector3.Lerp(readyLeftHand, swingLeftHand, poseBlend);

                    // Outward-downward elbow pole hints for natural athletic batting posture
                    Vector3 rPole = torsoCenter + rigRight * 0.65f - rigForward * 0.15f - Vector3.up * 0.35f;
                    Vector3 lPole = torsoCenter - rigRight * 0.65f - rigForward * 0.10f - Vector3.up * 0.35f;

                    SolveTwoBoneIK(rUpper, rLower, rHand, targetRightHand, rPole, rLen1, rLen2);
                    SolveTwoBoneIK(lUpper, lLower, lHand, targetLeftHand, lPole, lLen1, lLen2);

                    // 3. Wrist Snap on RightHand:
                    // Cock bat barrel back behind right shoulder at wind-up, whip cleanly level through contact & follow-through!
                    float wristRollZ = Mathf.Lerp(42f, -48f, (s + 1f) * 0.5f) * poseBlend;
                    float wristPitchX = (-14f * (1f - Mathf.Abs(s)) + 18f * Mathf.Abs(s)) * poseBlend;
                    rHand.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm/RightHand"]
                                        * Quaternion.Euler(wristPitchX, 0f, wristRollZ);

                    lHand.localRotation = restLocalRots["Chibi_Base_Rig/Root/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm/LeftHand"];

                    // 4. Record all upper-body localRotation keyframes with strict quaternion hemisphere continuity
                    foreach (string path in UpperBodyPaths)
                    {
                        Quaternion q = bones[path].localRotation;
                        if (prevQuat.TryGetValue(path, out Quaternion prev) && Quaternion.Dot(prev, q) < 0f)
                        {
                            q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        }
                        prevQuat[path] = q;

                        AnimationCurve[] c = curveMap[path];
                        c[0].AddKey(time, q.x);
                        c[1].AddKey(time, q.y);
                        c[2].AddKey(time, q.z);
                        c[3].AddKey(time, q.w);
                    }
                }

                // Clear old curves (removes ALL Hips/Leg curves -> pure Upper-Body clip!)
                clip.ClearCurves();
                clip.frameRate = 30f;

                foreach (string path in UpperBodyPaths)
                {
                    AnimationCurve[] c = curveMap[path];
                    clip.SetCurve(path, typeof(Transform), "localRotation.x", c[0]);
                    clip.SetCurve(path, typeof(Transform), "localRotation.y", c[1]);
                    clip.SetCurve(path, typeof(Transform), "localRotation.z", c[2]);
                    clip.SetCurve(path, typeof(Transform), "localRotation.w", c[3]);
                }

                clip.EnsureQuaternionContinuity();

                // Ensure non-looping
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                if (createdNew)
                {
                    AssetDatabase.CreateAsset(clip, AnimPath);
                }
                else
                {
                    EditorUtility.SetDirty(clip);
                }
                AssetDatabase.SaveAssets();

                if (logResult)
                {
                    Debug.Log($"[BaseballBatAnimBuilder] Rebuilt UPPER-BODY-ONLY Baseball Batting Swing animation at {AnimPath} (12 upper-body bones, 0 leg curves, 0 quaternion flips).");
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRig);
            }
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Clean analytic 2-bone IK solver operating directly on Unity Transform world positions & rotations.
        /// Keeps elbows bent cleanly toward poleTarget with zero flipping.
        /// </summary>
        private static void SolveTwoBoneIK(
            Transform upper,
            Transform lower,
            Transform end,
            Vector3 targetPos,
            Vector3 polePos,
            float len1,
            float len2)
        {
            Vector3 a = upper.position;
            Vector3 toTarget = targetPos - a;
            float dist = toTarget.magnitude;
            float minDist = Mathf.Abs(len1 - len2) + 0.01f;
            float maxDist = (len1 + len2) - 0.005f;
            dist = Mathf.Clamp(dist, minDist, maxDist);

            Vector3 dir = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : Vector3.forward;

            // Law of cosines for shoulder angle
            float cosAngleA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float angleA = Mathf.Acos(cosAngleA);

            // Orthonormal bend plane facing polePos
            Vector3 toPole = polePos - a;
            Vector3 bendDir = toPole - Vector3.Dot(toPole, dir) * dir;
            if (bendDir.sqrMagnitude < 1e-6f)
            {
                bendDir = Vector3.Cross(dir, Vector3.up);
                if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.right;
            }
            bendDir.Normalize();

            Vector3 desiredElbowPos = a + (dir * Mathf.Cos(angleA) + bendDir * Mathf.Sin(angleA)) * len1;

            // 1. Aim upper arm bone from current (lower - upper) to desired (desiredElbowPos - upper)
            Vector3 curUpperVec = (lower.position - upper.position).normalized;
            Vector3 desUpperVec = (desiredElbowPos - upper.position).normalized;
            if (curUpperVec.sqrMagnitude > 1e-6f && desUpperVec.sqrMagnitude > 1e-6f)
            {
                Quaternion deltaUpper = Quaternion.FromToRotation(curUpperVec, desUpperVec);
                upper.rotation = deltaUpper * upper.rotation;
            }

            // 2. Aim lower arm bone from current (end - lower) to desired (targetPos - lower)
            Vector3 curLowerVec = (end.position - lower.position).normalized;
            Vector3 desLowerVec = (targetPos - lower.position).normalized;
            if (curLowerVec.sqrMagnitude > 1e-6f && desLowerVec.sqrMagnitude > 1e-6f)
            {
                Quaternion deltaLower = Quaternion.FromToRotation(curLowerVec, desLowerVec);
                lower.rotation = deltaLower * lower.rotation;
            }
        }
    }
}
#endif
