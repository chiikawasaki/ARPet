using System.Collections.Generic;
using UnityEngine;
using Oculus.Haptics;

// 頭を撫でると犬が反応する処理
// パラメータをDBに管理させているので、タイミングのいいところでローカルに持ってくるとか記録する必要がある

public class HeadPetting : MonoBehaviour
{
    // 撫でてるかどうかのフラグ
    private bool _isPatting = false;
    // アニメーター
    private Animator _animator;
    // 開始遅延 (0.5秒)を管理するもの
    private Coroutine _startDelayCoroutine;
    // 終了遅延 (1秒)を管理するもの
    private Coroutine _endDelayCoroutine;
    // 撫で開始時刻
    private float _pettingStartTime;

    // 撫で開始判定を行うまでの時間
    [SerializeField] private float PetStartDelay = 0.5f;
    // 撫で終了判定を行うまでの時間
    [SerializeField] private float PetEndDelay = 1f;

     // VivrationAPIClientのクラスがあるオブジェクトをアタッチ
    [SerializeField]
    private VibrationAPIClient vibrationAPIClient;
    // HapticManagerのクラスがあるオブジェクトをアタッチ
    [SerializeField]
    private HapticManager hapticManager;
    // 手の接触と離脱を検知するクラス
    [SerializeField] 
    private ContactDetector contactDetector;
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
    }

    private void OnHandContactChanged(HandSide hand, bool isTouching)
    {
        Controller controller = hand == HandSide.Left ? Controller.Left : Controller.Right;
        // isTouchingが true => 手が触れた時の処理
        if(isTouching){
            bool bothHandsTouching = contactDetector.IsLeftTouching && contactDetector.IsRightTouching;
            // 両手で触れていない-> 片手で初めて触れた->撫で開始
            if(!bothHandsTouching)
            {
                OnTouchStart();
            }
            if(_currentClip != null)
            {
                hapticManager.PlayClip(_currentClip, controller);
            }
        }
        else
        {
            hapticManager.Stop(controller);
            // 両手が離れている場合
            if(!contactDetector.IsHandsTouching)
            {
                OnTouchEnd();
            }
        }
    }


    private void OnTouchStart()
    {
        // 既存の終了遅延があれば停止
        // 撫でている途中に前の記録で離れたとされないようにする
        if (_endDelayCoroutine != null)
        {
            StopCoroutine(_endDelayCoroutine);
            _endDelayCoroutine = null;
        }

        // すでに撫で開始済みなら、離れた判定を取り消すだけにする
        // 触り直すたびに振動APIへリクエストしない
        if (_isPatting)
            return;

        Debug.Log("撫で動作開始 - 0.5秒待機中...");

        // 0.5秒遅延でアニメーション開始
        if (_startDelayCoroutine != null)
            StopCoroutine(_startDelayCoroutine);

        _startDelayCoroutine = StartCoroutine(StartPetAnimation());
    }

    private void OnTouchEnd()
    {
        Debug.Log("撫で動作終了 - 1秒待機中...");
        
        // 開始遅延があれば停止
        if (_startDelayCoroutine != null)
        {
            StopCoroutine(_startDelayCoroutine);
            _startDelayCoroutine = null;
        }
        
        // 1秒遅延で終了処理
        if (_endDelayCoroutine != null)
            StopCoroutine(_endDelayCoroutine);
            
        _endDelayCoroutine = StartCoroutine(EndPetAnimation());
    }
    
    // 撫で開始の処理
    private System.Collections.IEnumerator StartPetAnimation()
    {
        yield return new WaitForSeconds(PetStartDelay);
        
        // 0.5秒後、まだ触れていたらアニメーション開始
        if (contactDetector.IsHandsTouching)
        {
            // リクエストより先に立てて、この撫でセッション中の再送を止める
            _isPatting = true;
            _pettingStartTime = Time.time;

            if (_animator != null)
            {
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
        // 開始待機コルーチンが終了したことを表す
        _startDelayCoroutine = null;
    }

    private void StartVibration(string patternName)
    {
        _vibrationRequest = null;
        // 両手が一時的に離れていても、終了待ちの間はクリップを保持する
        _currentClip = hapticManager.GetClipOrDefault(patternName);
        if (_currentClip == null)
            return;

        // APIの応答を待つ間に、触れている手が変わることがある
        if (contactDetector.IsLeftTouching)
            hapticManager.PlayClip(_currentClip, Controller.Left);
        if (contactDetector.IsRightTouching)
            hapticManager.PlayClip(_currentClip, Controller.Right);
    }
    
    // 撫で終わりの処理
    private System.Collections.IEnumerator EndPetAnimation()
    {
        yield return new WaitForSeconds(PetEndDelay);
        
        // 1秒後、まだ離れたままなら終了処理
        if (!contactDetector.IsHandsTouching)
        {
            // 撫でていた時間を計算
            float pettingDuration = 0f;
            if (_isPatting)
            {
                pettingDuration = Time.time - _pettingStartTime;
            }
            
            Debug.Log("🐕 1秒経過！撫で終了処理開始");
            Debug.Log($"🐕 撫でていた時間: {pettingDuration:F2}秒");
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
                Debug.Log("🐕 Breathingアニメーション再生！");
            }
            else
            {
                Debug.LogWarning("⚠️ Animatorが見つかりません");
            }
        }
        
        _endDelayCoroutine = null;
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
        _isPatting = false;
    }

    private void OnDisable()
    {
        if (contactDetector != null)
        {
            contactDetector.HandContactChanged -= OnHandContactChanged;
        }
        ResetPetting();
        StopAllCoroutines();
        _startDelayCoroutine = null;
        _endDelayCoroutine = null;
        if (hapticManager != null)
            hapticManager.Stop(Controller.Both);
    }
}
