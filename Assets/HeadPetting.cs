using System.Collections.Generic;
using UnityEngine;
using Oculus.Haptics;

// 頭を撫でると犬が反応する処理
// パラメータをDBに管理させているので、タイミングのいいところでローカルに持ってくるとか記録する必要がある

public class HeadPetting : MonoBehaviour
{
    // 指などのコライダーが1つでも残っていれば、その手はまだ触れている
    // 
    private readonly HashSet<Collider> _leftColliders = new HashSet<Collider>();
    private readonly HashSet<Collider> _rightColliders = new HashSet<Collider>();
    private bool IsTouching => _leftColliders.Count > 0 || _rightColliders.Count > 0;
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

    //　犬の頭のコライダー
    [SerializeField] private Collider headCollider;
    // 撫で開始判定を行うまでの時間
    [SerializeField] private float PetStartDelay = 0.5f;
    // 撫で終了判定を行うまでの時間
    [SerializeField] private float PetEndDelay = 1f;

    [SerializeField]
    private VibrationAPIClient vibrationAPIClient;
    [SerializeField]
    private HapticManager hapticManager;

    private Transform left;
    private Transform right;

    // 撫で始めに選んだ振動を、途中から触れた手にも使う
    private HapticClip _currentClip;
    private Coroutine _vibrationRequest;

    void Start()
    {
        if (headCollider != null)
        {
            headCollider.isTrigger = true;
        }
        else
        {
            Debug.LogError("Head Colliderが設定されていません");
        }

        _animator = GetComponent<Animator>();

        // 犬が生成されたときに一度だけ探す。手のオブジェクトを取得
        GameObject leftObject = GameObject.Find("LeftInteractions");
        GameObject rightObject = GameObject.Find("RightInteractions");

        if (leftObject != null)
        {
            left = leftObject.transform;
        }
        else
        {
            Debug.LogWarning("LeftInteractionsが見つかりません");
        }
        if (rightObject != null)
        {
            right = rightObject.transform;
        }
        else
        {
            Debug.LogWarning("RightInteractionsが見つかりません");
        }
    }

    
    //トリガーコライダーに何かが侵入した時に発火するUnityの組み込み関数
    void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled)
            return;

        if (left != null && other.transform.IsChildOf(left))
            OnHandEnter(other, _leftColliders, Controller.Left);
        else if (right != null && other.transform.IsChildOf(right))
            OnHandEnter(other, _rightColliders, Controller.Right);
    }

    private void OnHandEnter(Collider other, HashSet<Collider> colliders, Controller hand)
    {
        bool wasTouching = IsTouching;
        // 同じ手の指が増えても、振動を先頭から再生し直さない
        if (!colliders.Add(other) || colliders.Count > 1)
            return;

        if (!wasTouching)
            OnTouchStart();

        // 途中参加、または終了待ちの間に触れ直した場合
        if (_currentClip != null)
            hapticManager.PlayClip(_currentClip, hand);
    }

    void OnTriggerExit(Collider other)
    {
        if (_leftColliders.Remove(other) && _leftColliders.Count == 0)
            OnHandExit(Controller.Left);
        else if (_rightColliders.Remove(other) && _rightColliders.Count == 0)
            OnHandExit(Controller.Right);
    }

    // コライダーが無効化・破棄されると OnTriggerExit が来ないことがある
    void FixedUpdate()
    {
        if (!IsTouching)
            return;

        RemoveInactiveColliders(_leftColliders, Controller.Left);
        RemoveInactiveColliders(_rightColliders, Controller.Right);
    }

    private void RemoveInactiveColliders(HashSet<Collider> colliders, Controller hand)
    {
        if (colliders.Count == 0)
            return;

        if (IsInactive(headCollider))
            colliders.Clear();
        else
            colliders.RemoveWhere(col => IsInactive(col));

        if (colliders.Count == 0)
            OnHandExit(hand);
    }

    private static bool IsInactive(Collider col)
    {
        return col == null || !col.enabled || !col.gameObject.activeInHierarchy;
    }

    private void OnHandExit(Controller hand)
    {
        // 振動はすぐ止める。犬の終了判定は両手が離れてから
        if (hapticManager != null)
            hapticManager.Stop(hand);

        if (!IsTouching)
            OnTouchEnd();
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
        if (IsTouching)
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
        if (_leftColliders.Count > 0)
            hapticManager.PlayClip(_currentClip, Controller.Left);
        if (_rightColliders.Count > 0)
            hapticManager.PlayClip(_currentClip, Controller.Right);
    }
    
    // 撫で終わりの処理
    private System.Collections.IEnumerator EndPetAnimation()
    {
        yield return new WaitForSeconds(PetEndDelay);
        
        // 1秒後、まだ離れたままなら終了処理
        if (!IsTouching)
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
        ResetPetting();
        StopAllCoroutines();
        _startDelayCoroutine = null;
        _endDelayCoroutine = null;
        _leftColliders.Clear();
        _rightColliders.Clear();
        if (hapticManager != null)
            hapticManager.Stop(Controller.Both);
    }
}
