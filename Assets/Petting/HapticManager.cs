
using UnityEngine;
using Oculus.Haptics;

public class HapticManager : MonoBehaviour
{
    // AIが返す名前とHapticClipを対応付ける
    [System.Serializable]
    public class HapticPattern
    {
        public string patternName;
        public HapticClip clip;
    }

    [Header("デフォルト振動")]
    [SerializeField] private HapticClip defaultClip;

    [Header("振動パターン一覧")]
    [SerializeField] private HapticPattern[] hapticPatterns;

    // 片手の再生・停止がもう片方に影響しないように分ける
    private HapticClipPlayer leftPlayer;
    private HapticClipPlayer rightPlayer;

    // 名前から振動パターンを検索
    public HapticClip FindClip(string patternName)
    {
        if (string.IsNullOrEmpty(patternName))
            return null;

        if (hapticPatterns == null)
            return null;

        foreach (var pattern in hapticPatterns)
        {
            if (pattern != null &&
                pattern.patternName == patternName)
            {
                return pattern.clip;
            }
        }

        return null;
    }

    // AIを使わない場合や、指定されたパターンがない場合はデフォルトを使う
    public HapticClip GetClipOrDefault(string patternName)
    {
        HapticClip selectedClip = FindClip(patternName);
        if (selectedClip == null)
            selectedClip = defaultClip;

        if (selectedClip == null)
            Debug.LogWarning("再生可能な振動がありません");

        return selectedClip;
    }

    public virtual void PlayClip(HapticClip clip, Controller hand)
    {
        if (hand == Controller.Left || hand == Controller.Both)
            PlayLoop(ref leftPlayer, clip, Controller.Left);
        if (hand == Controller.Right || hand == Controller.Both)
            PlayLoop(ref rightPlayer, clip, Controller.Right);
    }

    private void PlayLoop(ref HapticClipPlayer player, HapticClip clip, Controller hand)
    {
        if (player == null)
            player = new HapticClipPlayer(clip);
        else
            player.clip = clip;

        player.isLooping = true;
        player.Play(hand);
    }

    public virtual void Stop(Controller hand)
    {
        if (hand == Controller.Left || hand == Controller.Both)
            leftPlayer?.Stop();
        if (hand == Controller.Right || hand == Controller.Both)
            rightPlayer?.Stop();
    }

    // リソースの解放
    private void OnDestroy()
    {
        leftPlayer?.Dispose();
        rightPlayer?.Dispose();
    }
}
