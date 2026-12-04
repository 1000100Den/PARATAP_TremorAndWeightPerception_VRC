using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;

// PARATAP_TremorAndWeightPerception_VRC v0.1.8
// Proxy-hand implementation of Kansaku & Watanabe (VRST '26):
// vertical-only C/D gain anchored at the grab height, plus a 10 Hz sinusoidal
// tremor added along the player-facing diagonal. Right hand only (kickoff decision).
// Sync mode is None: every object driven by this script is local-only, so each
// client sees the proxy hand at their own hand.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ProxyHandTremorController : UdonSharpBehaviour
{
    [Header("Proxy hand (built by the Editor builder)")]
    public Transform handRoot;
    // 15 joints in builder order: index(3), middle(3), ring(3), pinky(3), thumb(3).
    public Transform[] fingerJoints;
    // Max flexion in degrees per joint, same order as fingerJoints.
    public float[] fingerMaxCurl;

    [Header("Hand calibration (controller origin -> hand model)")]
    // Applied in tracking space: handPos = trackedPos + trackedRot * positionOffset.
    public Vector3 positionOffset = new Vector3(0f, -0.02f, 0.03f);
    public Vector3 rotationOffsetEuler = new Vector3(0f, 0f, 0f);

    [Header("Boxes")]
    // 0 = reference box (conditions are forced to c=1, tremor=0 while it is held),
    // 1 = comparison box (panel conditions apply).
    public Transform[] boxes;
    public Transform[] boxGrabPoints;
    public Transform[] boxTargetBars;
    public float grabRadius = 0.14f;

    [Header("Conditions (selected from the panel)")]
    public float cdRatio = 0.8f;
    public float tremorMm = 5f;

    [Header("Tremor")]
    public float tremorFrequencyHz = 10f;

    [Header("Debug")]
    public Text debugText;
    public bool verboseLog = true;

    // ---- runtime state ----
    private VRCPlayerApi localPlayer;
    private Quaternion[] fingerBaseRotations;
    private Vector3[] boxHomePositions;
    private Quaternion[] boxHomeRotations;
    private Renderer[] targetBarRenderers;

    private bool holding;
    private int heldBoxIndex = -1;
    private float grabRealY;          // y0 in the paper: real hand height at grab
    private float grabTime;
    private Vector3 grabBoxOffset;    // box position - proxy hand position at grab
    private float maxDeviation;       // max |displayY - realY| during current hold
    private bool reachedTarget;

    private float curlAmount;         // 0 = open, 1 = fist
    private float releaseBlend = 1f;  // 1 = fully back to the real hand after release
    private Vector3 lastDeviation;    // deviation kept while releaseBlend recovers

    private int resettingBoxIndex = -1;
    private float resetT;

    private void Start()
    {
        localPlayer = Networking.LocalPlayer;

        if (fingerJoints != null)
        {
            fingerBaseRotations = new Quaternion[fingerJoints.Length];
            for (int i = 0; i < fingerJoints.Length; i++)
            {
                if (fingerJoints[i] != null) fingerBaseRotations[i] = fingerJoints[i].localRotation;
            }
        }

        if (boxes != null)
        {
            boxHomePositions = new Vector3[boxes.Length];
            boxHomeRotations = new Quaternion[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                if (boxes[i] != null)
                {
                    boxHomePositions[i] = boxes[i].position;
                    boxHomeRotations[i] = boxes[i].rotation;
                }
            }
        }

        if (boxTargetBars != null)
        {
            targetBarRenderers = new Renderer[boxTargetBars.Length];
            for (int i = 0; i < boxTargetBars.Length; i++)
            {
                if (boxTargetBars[i] != null) targetBarRenderers[i] = boxTargetBars[i].GetComponent<Renderer>();
            }
        }

        Log("Start: proxy hand controller ready. c=" + cdRatio + " tremor=" + tremorMm + "mm");
    }

    // ---------- input: custom grab (no VRCPickup, see research/02) ----------

    public override void InputGrab(bool value, UdonInputEventArgs args)
    {
        if (args.handType != HandType.RIGHT) return;
        if (value)
        {
            TryGrab();
        }
        else
        {
            Release("grip released");
        }
    }

    public override void InputDrop(bool value, UdonInputEventArgs args)
    {
        if (args.handType != HandType.RIGHT) return;
        if (value) Release("InputDrop");
    }

    private void TryGrab()
    {
        if (holding || localPlayer == null) return;

        Vector3 handPos = GetRealHandPosition();
        for (int i = 0; i < boxGrabPoints.Length; i++)
        {
            if (boxGrabPoints[i] == null || boxes[i] == null) continue;
            if (resettingBoxIndex == i) continue;
            float dist = Vector3.Distance(handPos, boxGrabPoints[i].position);
            if (dist <= grabRadius)
            {
                holding = true;
                heldBoxIndex = i;
                grabRealY = handPos.y;
                grabTime = Time.time;
                maxDeviation = 0f;
                reachedTarget = false;
                releaseBlend = 0f;
                lastDeviation = Vector3.zero;

                Vector3 proxyPos = ComputeProxyPosition(handPos);
                grabBoxOffset = boxes[i].position - proxyPos;
                SetBarColor(i, false);
                Log("Grab box " + i + " y0=" + grabRealY.ToString("F3")
                    + " effC=" + EffectiveCd().ToString("F2")
                    + " effTremor=" + EffectiveTremorMm().ToString("F1") + "mm");
                return;
            }
        }
    }

    private void Release(string reason)
    {
        if (!holding) return;
        holding = false;
        Log("Release box " + heldBoxIndex + " (" + reason + ") holdTime="
            + (Time.time - grabTime).ToString("F2") + "s maxDeviation="
            + maxDeviation.ToString("F3") + "m reached=" + reachedTarget);
        resettingBoxIndex = heldBoxIndex;
        resetT = 0f;
        heldBoxIndex = -1;
        // releaseBlend recovers in PostLateUpdate: the deviation decays instead of snapping.
    }

    // ---------- per-frame ----------

    public override void PostLateUpdate()
    {
        if (localPlayer == null || handRoot == null) return;

        VRCPlayerApi.TrackingData hand = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand);
        Vector3 realPos = hand.position + hand.rotation * positionOffset;
        Quaternion realRot = hand.rotation * Quaternion.Euler(rotationOffsetEuler);

        Vector3 proxyPos = ComputeProxyPosition(realPos);
        handRoot.position = proxyPos;
        handRoot.rotation = realRot;

        // Finger curl follows the hold state.
        float curlTarget = holding ? 1f : 0f;
        curlAmount = Mathf.MoveTowards(curlAmount, curlTarget, Time.deltaTime * 6f);
        ApplyCurl();

        // Held box follows the proxy hand with the offset captured at grab.
        if (holding && heldBoxIndex >= 0 && boxes[heldBoxIndex] != null)
        {
            boxes[heldBoxIndex].position = proxyPos + grabBoxOffset;
            CheckTarget(heldBoxIndex);
        }

        // Released box glides back home, then the next trial can start.
        if (resettingBoxIndex >= 0)
        {
            resetT += Time.deltaTime / 0.8f;
            Transform b = boxes[resettingBoxIndex];
            if (b != null)
            {
                b.position = Vector3.Lerp(b.position, boxHomePositions[resettingBoxIndex], Mathf.Clamp01(resetT));
                b.rotation = Quaternion.Slerp(b.rotation, boxHomeRotations[resettingBoxIndex], Mathf.Clamp01(resetT));
            }
            if (resetT >= 1f) resettingBoxIndex = -1;
        }

        UpdateDebug(realPos, proxyPos);
    }

    // Display position. While not holding this is the real hand position.
    // While holding: vertical C/D gain around y0, tremor on top, and after a
    // release the previous deviation decays over ~0.2 s (releaseBlend 0 -> 1).
    private Vector3 ComputeProxyPosition(Vector3 realPos)
    {
        if (holding)
        {
            float c = EffectiveCd();
            float displayY = grabRealY + c * (realPos.y - grabRealY);
            Vector3 pos = new Vector3(realPos.x, displayY, realPos.z);

            float d = EffectiveTremorMm() * 0.001f;
            if (d > 0f)
            {
                float s = d * Mathf.Sin(2f * Mathf.PI * tremorFrequencyHz * (Time.time - grabTime));
                pos += TremorDirection() * s;
            }

            float dev = Mathf.Abs(displayY - realPos.y);
            if (dev > maxDeviation) maxDeviation = dev;
            lastDeviation = pos - realPos;
            return pos;
        }

        if (releaseBlend < 1f)
        {
            releaseBlend = Mathf.Clamp01(releaseBlend + Time.deltaTime / 0.2f);
            return realPos + lastDeviation * (1f - releaseBlend);
        }

        return realPos;
    }

    // Paper adds the same F(t) to x, y, z (world axes, seated facing forward).
    // Here the diagonal is defined in the player's facing frame so the direction
    // stays constant relative to the user (intentional change, research/02).
    private Vector3 TremorDirection()
    {
        VRCPlayerApi.TrackingData head = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 fwd = head.rotation * Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        // (right + up + forward) with each axis receiving the same F(t): not normalized,
        // matching the paper's per-axis addition.
        return right + Vector3.up + fwd;
    }

    private Vector3 GetRealHandPosition()
    {
        VRCPlayerApi.TrackingData hand = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand);
        return hand.position + hand.rotation * positionOffset;
    }

    private float EffectiveCd()
    {
        // Reference box is always presented without manipulation.
        return (holding && heldBoxIndex == 0) ? 1f : cdRatio;
    }

    private float EffectiveTremorMm()
    {
        return (holding && heldBoxIndex == 0) ? 0f : tremorMm;
    }

    private void CheckTarget(int i)
    {
        if (reachedTarget || boxTargetBars == null || i >= boxTargetBars.Length || boxTargetBars[i] == null) return;
        if (boxes[i].position.y >= boxTargetBars[i].position.y)
        {
            reachedTarget = true;
            SetBarColor(i, true);
            Log("Target reached box " + i + " at t=" + (Time.time - grabTime).ToString("F2") + "s");
        }
    }

    private void SetBarColor(int i, bool reached)
    {
        if (targetBarRenderers == null || i >= targetBarRenderers.Length || targetBarRenderers[i] == null) return;
        targetBarRenderers[i].material.color = reached ? Color.green : Color.yellow;
    }

    private void ApplyCurl()
    {
        if (fingerJoints == null || fingerBaseRotations == null) return;
        for (int i = 0; i < fingerJoints.Length; i++)
        {
            if (fingerJoints[i] == null) continue;
            float maxDeg = (fingerMaxCurl != null && i < fingerMaxCurl.Length) ? fingerMaxCurl[i] : 70f;
            // Builder convention: local +X is the flexion axis, +rotation curls toward the palm.
            fingerJoints[i].localRotation = fingerBaseRotations[i] * Quaternion.Euler(curlAmount * maxDeg, 0f, 0f);
        }
    }

    // ---------- panel API (wire UI buttons to these via SendCustomEvent) ----------

    public void SetGain100() { cdRatio = 1.0f; Log("Panel: C/D = 1.0"); }
    public void SetGain080() { cdRatio = 0.8f; Log("Panel: C/D = 0.8"); }
    public void SetGain060() { cdRatio = 0.6f; Log("Panel: C/D = 0.6"); }
    public void SetGain040() { cdRatio = 0.4f; Log("Panel: C/D = 0.4"); }

    public void SetTremor0() { tremorMm = 0f; Log("Panel: tremor = 0mm"); }
    public void SetTremor1() { tremorMm = 1f; Log("Panel: tremor = 1mm"); }
    public void SetTremor3() { tremorMm = 3f; Log("Panel: tremor = 3mm"); }
    public void SetTremor5() { tremorMm = 5f; Log("Panel: tremor = 5mm"); }
    public void SetTremor7() { tremorMm = 7f; Log("Panel: tremor = 7mm"); }
    public void SetTremor9() { tremorMm = 9f; Log("Panel: tremor = 9mm"); }

    public void ResetBoxes()
    {
        if (boxes == null) return;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i] == null) continue;
            boxes[i].position = boxHomePositions[i];
            boxes[i].rotation = boxHomeRotations[i];
            SetBarColor(i, false);
        }
        resettingBoxIndex = -1;
        Log("Panel: boxes reset");
    }

    // Calibration nudges: 5 mm steps in tracking space, applied to positionOffset.
    public void CalibXPlus() { positionOffset.x += 0.005f; LogOffset(); }
    public void CalibXMinus() { positionOffset.x -= 0.005f; LogOffset(); }
    public void CalibYPlus() { positionOffset.y += 0.005f; LogOffset(); }
    public void CalibYMinus() { positionOffset.y -= 0.005f; LogOffset(); }
    public void CalibZPlus() { positionOffset.z += 0.005f; LogOffset(); }
    public void CalibZMinus() { positionOffset.z -= 0.005f; LogOffset(); }

    private void LogOffset()
    {
        Log("Calib positionOffset = " + positionOffset.ToString("F3"));
    }

    // Rotation calibration nudges: 5-degree steps, applied to rotationOffsetEuler
    // (controller-local axes: realRot = trackedRot * Euler(rotationOffsetEuler)).
    // Added in v0.1.8: the real-device check found the hand orientation could not
    // be aligned at runtime because only position had panel buttons.
    public void RotXPlus() { rotationOffsetEuler.x += 5f; LogRotOffset(); }
    public void RotXMinus() { rotationOffsetEuler.x -= 5f; LogRotOffset(); }
    public void RotYPlus() { rotationOffsetEuler.y += 5f; LogRotOffset(); }
    public void RotYMinus() { rotationOffsetEuler.y -= 5f; LogRotOffset(); }
    public void RotZPlus() { rotationOffsetEuler.z += 5f; LogRotOffset(); }
    public void RotZMinus() { rotationOffsetEuler.z -= 5f; LogRotOffset(); }

    private void LogRotOffset()
    {
        Log("Calib rotationOffsetEuler = " + rotationOffsetEuler.ToString("F1"));
    }

    // ---------- diagnostics ----------

    private void UpdateDebug(Vector3 realPos, Vector3 proxyPos)
    {
        if (debugText == null) return;
        string state = holding ? ("HOLD box " + heldBoxIndex) : "idle";
        debugText.text =
            "PARATAP Tremor v0.1.8  " + state + "\n" +
            "panel: C/D=" + cdRatio.ToString("F1") + "  tremor=" + tremorMm.ToString("F0") + "mm  (reference box is always 1.0 / 0mm)\n" +
            "realY=" + realPos.y.ToString("F3") + "  dispY=" + proxyPos.y.ToString("F3") +
            "  dev=" + (proxyPos.y - realPos.y).ToString("F3") + "m  maxDev=" + maxDeviation.ToString("F3") + "m\n" +
            "posOffset=" + positionOffset.ToString("F3") + "  rotOffset=" + rotationOffsetEuler.ToString("F1");
    }

    private void Log(string msg)
    {
        if (verboseLog) Debug.Log("[PARATAP_Tremor] " + msg);
    }
}
