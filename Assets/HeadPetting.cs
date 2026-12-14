using System.Collections.Generic;
using UnityEngine;
using Oculus.Haptics;

// 頭を撫でると犬が反応する処理
// パラメータをDBに管理させているので、タイミングのいいところでローカルに持ってくるとか記録する必要がある

public class HeadPetting : MonoBehaviour
{
    // 触ってるかどうかのフラグ
    private bool _isTouching = false;
    // 今ヘッドに触れている手のコライダー。1つでも残っていれば撫で継続
    private readonly HashSet<Collider> _touchingColliders = new HashSet<Collider>();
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

    private string touchHand = "";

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
        // 手かどうかをチェック（LeftInteractionsの子オブジェクトかどうか）
        if (!IsHandObject(other.gameObject))
            return;

        // すでに登録されていたら何もしない
        if (_touchingColliders.Contains(other))
            return;

        // 登録されていなければ追加する
        _touchingColliders.Add(other);

        UpdateTouchHand();

        // 最初の1つが入ったときだけ撫で開始
        if (_touchingColliders.Count != 1)
            return;

        _isTouching = true;
        Debug.Log("🖐️ [MyLog]手がコーギーの頭に触れました（コライダー判定）");
        OnTouchStart();
    }

    void OnTriggerExit(Collider other)
    {
        if (!_touchingColliders.Remove(other))
            return;

        // 他の手コライダーが残っていれば、まだ撫でている
        if (_touchingColliders.Count > 0)
        {
            UpdateTouchHand();
            return;
        }

        _isTouching = false;
        touchHand = "";
        Debug.Log("🖐️ 手がコーギーから離れました（コライダー判定）");
        OnTouchEnd();
    }

   // objが手（コントローラ）の子オブジェクトかどうかをチェックする関数
   private bool IsHandObject(GameObject obj)
   {
       // 左の子オブジェクトかチェック
       if (left != null && obj.transform.IsChildOf(left.transform))
       {
           return true;
       }

       // 右の子オブジェクトかチェック
       if (right != null && obj.transform.IsChildOf(right.transform))
       {
          return true;
       }
    return false;
   }

    // 残っているコライダーから、どちらの手で触れているかを決める
    private void UpdateTouchHand()
    {
        bool hasLeft = false;
        bool hasRight = false;

        foreach (var col in _touchingColliders)
        {
            if (col == null)
                continue;

            if (left != null && col.transform.IsChildOf(left))
                hasLeft = true;
            else if (right != null && col.transform.IsChildOf(right))
                hasRight = true;
        }

        if (hasLeft && !hasRight)
            touchHand = "left";
        else if (hasRight && !hasLeft)
            touchHand = "right";
        else
            touchHand = "";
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
        if (_isTouching)
        {
            // リクエストより先に立てて、この撫でセッション中の再送を止める
            _isPatting = true;
            _pettingStartTime = Time.time;

            if (_animator != null)
            {
                _animator.SetTrigger("PatHeadTrigger");
            }
            if (hapticManager == null){
                Debug.LogError("HapticManagerが設定されていません");
            }
            else if(vibrationAPIClient == null || !vibrationAPIClient.useAI)
            {
                Debug.LogError("VibrationAPIClientが設定されていません");
                hapticManager.PlayDefault(touchHand);
            }
            else
            {
                // 振動APIを呼び出し、振動を再生
                StartCoroutine(vibrationAPIClient.RequestAndPlayVibration(
                    onSuccess: response => {
                        // 既に撫で終わっていたら再生しない
                        if (!_isTouching || !_isPatting)
                            return;

                        hapticManager.PlayPattern(
                            response != null
                            ? response.vibration_pattern
                            : null,
                            touchHand
                        );
                    },
                    onError: error => {
                        Debug.Log("振動受信に失敗しました: " + error);
                        if (!_isTouching || !_isPatting)
                            return;
                            hapticManager.PlayDefault(touchHand);
                    }
                ));
            }
        }
        // 開始待機コルーチンが終了したことを表す
        _startDelayCoroutine = null;
    }
    
    // 撫で終わりの処理
    private System.Collections.IEnumerator EndPetAnimation()
    {
        yield return new WaitForSeconds(PetEndDelay);
        
        // 1秒後、まだ離れたままなら終了処理
        if (!_isTouching)
        {
            // 撫でていた時間を計算
            float pettingDuration = 0f;
            if (_isPatting)
            {
                pettingDuration = Time.time - _pettingStartTime;
            }
            
            Debug.Log("🐕 1秒経過！撫で終了処理開始");
            Debug.Log($"🐕 撫でていた時間: {pettingDuration:F2}秒");
            _isPatting = false;
             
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
}
