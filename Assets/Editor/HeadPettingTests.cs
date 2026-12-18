using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Oculus.Haptics;
using UnityEngine;
using UnityEngine.TestTools;

public class HeadPettingTests
{
    public class RecordingHaptics : HapticManager
    {
        public readonly List<Controller> Plays = new List<Controller>();
        public readonly HashSet<Controller> Active = new HashSet<Controller>();

        public override void PlayClip(HapticClip clip, Controller hand)
        {
            Plays.Add(hand);
            Active.Add(hand);
        }

        public override void Stop(Controller hand)
        {
            if (hand == Controller.Both)
                Active.Clear();
            else
                Active.Remove(hand);
        }
    }

    public class DelayedApi : VibrationAPIClient
    {
        public int Requests;
        public Action<VibrationResponse> Respond;

        public override IEnumerator RequestAndPlayVibration(
            Action<VibrationResponse> onSuccess, Action<string> onError)
        {
            Requests++;
            Respond = onSuccess;
            yield break;
        }
    }

    private GameObject root;
    private HeadPetting headPetting;
    private RecordingHaptics haptics;
    private DelayedApi api;
    private HapticClip clip;
    private Collider left;
    private Collider right;
    private ContactDetector contactDetector;
    private PettingDetector pettingDetector;
    private bool Patting;

    private static FieldInfo Field(Type type, string name)
    {
        return type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    }

    private Collider Finger(string name, Transform parent)
    {
        var finger = new GameObject(name);
        finger.transform.SetParent(parent);
        return finger.AddComponent<BoxCollider>();
    }

    // テスト環境をセットアップする
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        root = new GameObject("PettingTest");
        root.SetActive(false);
        left = Finger("LeftInteractions", root.transform);
        right = Finger("RightInteractions", root.transform);
        haptics = root.AddComponent<RecordingHaptics>();
        clip = ScriptableObject.CreateInstance<HapticClip>();
        Field(typeof(HapticManager), "defaultClip").SetValue(haptics, clip);
        api = root.AddComponent<DelayedApi>();
        api.useAI = false;
        var head = new GameObject("HeadPoint");
        // headをrootの子にする
        head.transform.SetParent(root.transform);
        var headCollider = head.AddComponent<BoxCollider>();
        // AddComponent -> ContactDetectorをアタッチ
        contactDetector = head.AddComponent<ContactDetector>();
        Field(typeof(ContactDetector), "targetCollider").SetValue(contactDetector, headCollider);
        headPetting = root.AddComponent<HeadPetting>();
        pettingDetector = head.AddComponent<PettingDetector>();
        Field(typeof(PettingDetector), "contactDetector").SetValue(pettingDetector, contactDetector);
        Field(typeof(HeadPetting), "pettingDetector").SetValue(headPetting, pettingDetector);
        Field(typeof(HeadPetting), "contactDetector").SetValue(headPetting, contactDetector);
        Field(typeof(HeadPetting), "hapticManager").SetValue(headPetting, haptics);
        Field(typeof(HeadPetting), "vibrationAPIClient").SetValue(headPetting, api);
        Patting = false;
        pettingDetector.PettingStarted += () => Patting = true;
        pettingDetector.PettingEnded += (duration) => Patting = false;
        root.SetActive(true);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        UnityEngine.Object.Destroy(root);
        UnityEngine.Object.Destroy(clip);
        yield return null;
        yield return new ExitPlayMode();
    }

    private static IEnumerator WaitForGameTime(float seconds)
    {
        double deadline = Time.timeAsDouble + seconds;
        double timeout = Time.realtimeSinceStartupAsDouble + 10;
        while (Time.timeAsDouble < deadline)
        {
            Assert.Less(Time.realtimeSinceStartupAsDouble, timeout);
            yield return null;
        }
    }

    private void Enter(Collider finger) => contactDetector.SendMessage("OnTriggerEnter", finger);
    private void Leave(Collider finger) => contactDetector.SendMessage("OnTriggerExit", finger);

    // 0.5秒の開始待ちが明けた時点で片手でも接触していれば撫で動作が始まる。
    [UnityTest]
    public IEnumerator ContactAtStartCheckBeginsPetting()
    {
        Enter(left);
        yield return WaitForGameTime(0.2f);
        Assert.IsFalse(Patting);
        yield return WaitForGameTime(0.4f);
        Assert.IsTrue(Patting);
    }

    // 開始判定前に最後の手を離すと撫で動作も振動も始まらない。
    [UnityTest]
    public IEnumerator ReleaseBeforeStartCancelsPetting()
    {
        api.useAI = true;
        Enter(left);
        yield return WaitForGameTime(0.2f);
        Leave(left);
        yield return WaitForGameTime(0.6f);
        Assert.IsFalse(Patting);
        Assert.Zero(api.Requests);
        Assert.IsEmpty(haptics.Plays);
    }

    // 同じ手の複数の指が触れても撫で開始時のAPIリクエストは1回だけ。
    [UnityTest]
    public IEnumerator MultipleFingersStartOnlyOnce()
    {
        api.useAI = true;
        var extra = Finger("Extra", left.transform);
        Enter(left);
        Enter(extra);
        yield return WaitForGameTime(0.6f);
        Assert.IsTrue(Patting);
        Assert.AreEqual(1, api.Requests);
    }

    // 両手が触れていれば両手が振動する。
    [UnityTest]
    public IEnumerator BothHandsVibrate()
    {
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
    }

    // 左手だけが触れていれば左手だけが振動する。
    [UnityTest]
    public IEnumerator LeftOnlyVibrates()
    {
        Enter(left);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEqual(new[] { Controller.Left }, haptics.Active);
    }

    // 右手の振動中に左手を加えると右手を再生し直さず両手が振動する。
    [UnityTest]
    public IEnumerator LeftJoinsWithoutRestartingRight()
    {
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Active);
        Enter(left);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        CollectionAssert.AreEqual(new[] { Controller.Right, Controller.Left }, haptics.Plays);
    }

    // 両手の振動中に右手を離すとすぐ止まり、左手は振動を続ける。
    [UnityTest]
    public IEnumerator LeavingRightStopsOnlyRight()
    {
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        Leave(right);
        CollectionAssert.AreEqual(new[] { Controller.Left }, haptics.Active);
        yield return WaitForGameTime(1.1f);
        Assert.IsTrue(Patting);
        CollectionAssert.AreEqual(new[] { Controller.Left }, haptics.Active);
    }

    // 右手だけが触れていれば右手だけが振動する。
    [UnityTest]
    public IEnumerator RightOnlyVibrates()
    {
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Active);
    }

    // 左手の振動中に右手を加えると左手を再生し直さず両手が振動する。
    [UnityTest]
    public IEnumerator RightJoinsWithoutRestartingLeft()
    {
        Enter(left);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEqual(new[] { Controller.Left }, haptics.Active);
        Enter(right);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        CollectionAssert.AreEqual(new[] { Controller.Left, Controller.Right }, haptics.Plays);
    }

    // 両手の振動中に左手を離すとすぐ止まり、右手は振動を続ける。
    [UnityTest]
    public IEnumerator LeavingLeftStopsOnlyLeft()
    {
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        Leave(left);
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Active);
        yield return WaitForGameTime(1.1f);
        Assert.IsTrue(Patting);
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Active);
    }

    // 同じ手の指を追加しても振動を再生し直さない。
    [UnityTest]
    public IEnumerator ExtraFingerDoesNotRestartPlayback()
    {
        var extra = Finger("Extra", left.transform);
        Enter(left);
        yield return WaitForGameTime(0.6f);
        Enter(extra);
        CollectionAssert.AreEqual(new[] { Controller.Left }, haptics.Plays);
    }

    // 同じ手の指が1本でも残れば振動を続ける。
    [UnityTest]
    public IEnumerator RemainingFingerKeepsVibrating()
    {
        var extra = Finger("Extra", left.transform);
        Enter(left);
        Enter(extra);
        yield return WaitForGameTime(0.6f);
        Leave(left);
        Assert.IsTrue(haptics.Active.Contains(Controller.Left));
    }

    // API応答前に片手を離した場合は応答時に触れている手だけが振動する。
    [UnityTest]
    public IEnumerator ResponsePlaysOnlyOnRemainingHand()
    {
        api.useAI = true;
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Assert.IsTrue(Patting);
        Assert.IsEmpty(haptics.Plays);
        Leave(left);
        api.Respond(new VibrationAPIClient.VibrationResponse());
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Plays);
    }

    // API応答前に両手を離したままなら応答後も振動しない。
    [UnityTest]
    public IEnumerator ResponseWithNoContactIsSilent()
    {
        api.useAI = true;
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Leave(left);
        Leave(right);
        api.Respond(new VibrationAPIClient.VibrationResponse());
        Assert.IsEmpty(haptics.Plays);
    }

    // 最後の手を離すと振動はすぐ止まる。
    [UnityTest]
    public IEnumerator LastReleaseStopsVibrationImmediately()
    {
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        Leave(left);
        Leave(right);
        Assert.IsEmpty(haptics.Active);
    }

    // 最後の手を離して1秒の終了待ちが明けると撫で動作が終了する。
    [UnityTest]
    public IEnumerator NoContactEndsPettingAfterDelay()
    {
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        CollectionAssert.AreEquivalent(new[] { Controller.Left, Controller.Right }, haptics.Active);
        Leave(left);
        Leave(right);
        yield return WaitForGameTime(0.8f);
        Assert.IsTrue(Patting);
        yield return WaitForGameTime(0.3f);
        Assert.IsFalse(Patting);
    }

    // 終了待ち中に触れ直すと終了を取り消し同じ撫で動作を続ける。
    [UnityTest]
    public IEnumerator ReentryCancelsPendingEnd()
    {
        api.useAI = true;
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Leave(left);
        Leave(right);
        api.Respond(new VibrationAPIClient.VibrationResponse());
        yield return WaitForGameTime(0.3f);
        Enter(right);
        Assert.IsTrue(Patting);
        yield return WaitForGameTime(0.9f);
        Assert.IsTrue(Patting);
    }

    // 終了待ち中に触れ直してもAPIを再リクエストしない。
    [UnityTest]
    public IEnumerator ReentryDoesNotRequestAgain()
    {
        api.useAI = true;
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Leave(left);
        Leave(right);
        api.Respond(new VibrationAPIClient.VibrationResponse());
        yield return WaitForGameTime(0.3f);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Assert.AreEqual(1, api.Requests);
    }

    // 終了待ち中に振動データを取得済みなら触れ直した手の振動をすぐ再開する。
    [UnityTest]
    public IEnumerator ReentryReusesAvailableClip()
    {
        api.useAI = true;
        Enter(left);
        Enter(right);
        yield return WaitForGameTime(0.6f);
        Leave(left);
        Leave(right);
        api.Respond(new VibrationAPIClient.VibrationResponse());
        yield return WaitForGameTime(0.3f);
        Enter(right);
        CollectionAssert.AreEqual(new[] { Controller.Right }, haptics.Active);
    }
}
