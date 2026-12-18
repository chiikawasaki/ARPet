using System.Collections.Generic;
using UnityEngine;
using Oculus.Haptics;

// 頭を撫でると犬が反応する処理
// パラメータをDBに管理させているので、タイミングのいいところでローカルに持ってくるとか記録する必要がある

public class HeadPetting : MonoBehaviour
{
    // アニメーター
    private Animator _animator;
     // VivrationAPIClientのクラスがあるオブジェクトをアタッチ
    [SerializeField]
    private VibrationAPIClient vibrationAPIClient;
    // HapticManagerのクラスがあるオブジェクトをアタッチ
    [SerializeField]
    private HapticManager hapticManager;
    // 手の接触と離脱を検知するクラス
    [SerializeField] 
    private ContactDetector contactDetector;
    // 撫で検知クラス
    [SerializeField]
    private PettingDetector pettingDetector;
    // 撫で始めに選んだ振動を、途中から触れた手にも使う
    // 今振動しているClipを入れる
    private HapticClip _currentClip;
    // 振動APIの応答を待つコルーチン　撫で終了時に停止するために使われる。
    private Coroutine _vibrationRequest;

    void Start()
    {
        _animator = GetComponent<Animator>();
    }

    private void OnEnable()
    {
        if (contactDetector == null)
        {
            Debug.LogError("[MyLog]: contactDetectorが設定されていません");
        }
        else
        {
            contactDetector.HandContactChanged += OnHandContactChanged;
        }
        if (pettingDetector == null)
        {
            Debug.LogError("[MyLog]: pettingDetectorが設定されていません");
        }
        else
        {
            pettingDetector.PettingStarted += OnPettingStarted;
            pettingDetector.PettingEnded += OnPettingEnded;
        }
    }

    private void OnHandContactChanged(HandSide hand, bool isTouching)
    {
        Controller controller = hand == HandSide.Left ? Controller.Left : Controller.Right;
        // isTouchingが true => 手が触れた時の処理
        if(isTouching){
            // すでに振動があった場合
            if(_currentClip != null)
            {
                hapticManager.PlayClip(_currentClip, controller);
            }
        }
        else
        {
            // 両手が離れた時、振動を止める
            hapticManager.Stop(controller);
        }
    }

     // PettingDetectorで撫で開始判定がされた時に発火する関数
    private void OnPettingStarted()
    {
        if (_animator != null)
        {
            // アニメーション再生
            _animator.SetTrigger("PatHeadTrigger");
        }
        if (hapticManager == null)
        {
            Debug.LogError("HapticManagerが設定されていません");
        }
        else if (vibrationAPIClient == null || !vibrationAPIClient.useAI)
        {
            StartVibration(null);
        }
        else
        {
            _vibrationRequest = StartCoroutine(vibrationAPIClient.RequestAndPlayVibration(
                onSuccess: response => StartVibration(response?.vibration_pattern),
                onError: error => {
                    Debug.Log("振動受信に失敗しました: " + error);
                    StartVibration(null);
                }
            ));
        }
    }

    // PettingDetectorで撫で終了判定がされた時に発火する関数
    private void OnPettingEnded(float pettingDuration)
    {
        Debug.Log($"[MyLog]: 撫でていた時間{pettingDuration:F2}秒");
            ResetPetting();
             
            // Breathingアニメーション再生
            if (_animator != null)
            {
                if (_animator.GetCurrentAnimatorStateInfo(0).IsName("PatHeadLoop"))
                {
                    _animator.SetTrigger("PatHeadEndTrigger");
                }
                else
                {
                    _animator.Play("Breathing");
                }
            }
            else
            {
                Debug.LogWarning("[MyLog]:Animatorが見つかりません");
            }
    }

    private void StartVibration(string patternName)
    {
        _vibrationRequest = null;
        // 両手が一時的に離れていても、終了待ちの間はクリップを保持する
        _currentClip = hapticManager.GetClipOrDefault(patternName);
        if (_currentClip == null)
            return;

        if (contactDetector.IsLeftTouching)
            hapticManager.PlayClip(_currentClip, Controller.Left);
        if (contactDetector.IsRightTouching)
            hapticManager.PlayClip(_currentClip, Controller.Right);
    }

    private void ResetPetting()
    {
        // 前の撫で動作の応答が、次の振動を上書きしないようにする
        if (_vibrationRequest != null)
        {
            StopCoroutine(_vibrationRequest);
            _vibrationRequest = null;
        }
        _currentClip = null;
    }

    private void OnDisable()
    {
        if (contactDetector != null)
        {
            contactDetector.HandContactChanged -= OnHandContactChanged;
        }
        if (pettingDetector != null)
        {
            pettingDetector.PettingStarted -= OnPettingStarted;
            pettingDetector.PettingEnded -= OnPettingEnded;
        }
        ResetPetting();
        StopAllCoroutines();
        if (hapticManager != null)
            hapticManager.Stop(Controller.Both);
    }
}
