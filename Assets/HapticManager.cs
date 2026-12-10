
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

    // 振動（HapticClip）を実際に再生するためのオブジェクト
    private HapticClipPlayer player;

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

    // HapticClipを再生
    public void PlayClip(HapticClip selectedClip)
    {
        // 見つからなければデフォルトを使用
        if (selectedClip == null)
            selectedClip = defaultClip;

        if (selectedClip == null)
        {
            Debug.LogWarning("再生可能な振動がありません");
            return;
        }

        if (player == null)
        {
            player = new HapticClipPlayer(selectedClip);
        }
        else
        {
            player.clip = selectedClip;
        }

        player.Play(Controller.Both);
    }

    // パターン名を指定して再生
    public void PlayPattern(string patternName)
    {
        HapticClip selectedClip = FindClip(patternName);
        PlayClip(selectedClip);
    }

    // デフォルト振動を再生
    public void PlayDefault()
    {
        PlayClip(defaultClip);
    }

    // リソースの解放
    private void OnDestroy()
    {
        player?.Dispose();
    }
}
