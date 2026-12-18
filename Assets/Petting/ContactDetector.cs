using UnityEngine;
using System.Collections.Generic;
using System;


public enum HandSide
{
    Left,
    Right
}

// 手の接触と離脱を検知するクラス

public class ContactDetector : MonoBehaviour
{   // HashSetは重複を許さないデータの集合
    // 同じ要素を何度追加しても1つしか保持しない
    // 今犬に触れている左手側のコライダーを入れる
    private readonly HashSet<Collider> _leftCollidersInDog = new HashSet<Collider>();
    // 今犬に触れている右手がわのコライダーを入れる
    private readonly HashSet<Collider> _rightCollidersInDog = new HashSet<Collider>();
    //左手が触れているかどうかのおフラグ
    public bool IsLeftTouching => _leftCollidersInDog.Count > 0;
    //右手が触れているかどうかのおフラグ
    public bool IsRightTouching => _rightCollidersInDog.Count > 0;
    // 触れているかどうかのフラグ
    public bool IsHandsTouching => IsLeftTouching || IsRightTouching;
    // 判定のための犬側のオブジェクトのコライダー 
    [SerializeField] private Collider targetCollider;

    public event Action<HandSide, bool>HandContactChanged;

    // 左手のコライダーをまとめる親オブジェクトのTransform
    private Transform left;
    // 右手のコライダーをまとめる親オブジェクトのTransform
    private Transform right;

    void Start()
    {
        if(targetCollider != null)
        {
            // 頭のコライダーをトリガーにし、手の接触と離脱を検知する。
            targetCollider.isTrigger = true;
        }
        else
        {
            Debug.LogError("[MyLog]: targetColliderが設定されていません");
        }

        // 犬が生成されたときに一度だけ探す。手のオブジェクトを取得
        GameObject leftObject = GameObject.Find("LeftInteractions");
        GameObject rightObject = GameObject.Find("RightInteractions");

        if (leftObject != null)
        {
            left = leftObject.transform;
        }
        else
        {
            Debug.LogWarning("[MyLog]: LeftInteractionsが見つかりません");
        }
        if (rightObject != null)
        {
            right = rightObject.transform;
        }
        else
        {
            Debug.LogWarning("[MyLog]: RightInteractionsが見つかりません");
        }
    }

    //トリガーコライダーに何かが侵入した時に発火するUnityの組み込み関数
    void OnTriggerEnter(Collider other)
    {   
        if (!isActiveAndEnabled)
            return;

        if (left != null && other.transform.IsChildOf(left))
        {
            OnHandEnter(other, _leftCollidersInDog, HandSide.Left);
        }
        else if (right != null && other.transform.IsChildOf(right))
        {
            OnHandEnter(other, _rightCollidersInDog, HandSide.Right);
        }
    }

    private void OnHandEnter(Collider other, HashSet<Collider> colliders, HandSide hand)
    {   
        // すでにHashSetに入っているか確認　入っていればfalse, 入っていなければ追加処理をしてtrueを返す
        bool wasAdded = colliders.Add(other);
        // 初めて手が触れた時にイベントを発火する
        if(wasAdded && colliders.Count == 1){
            HandContactChanged?.Invoke(hand, true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (_leftCollidersInDog.Remove(other) && _leftCollidersInDog.Count == 0)
        {
            HandContactChanged?.Invoke(HandSide.Left, false);
        }
        else if (_rightCollidersInDog.Remove(other) && _rightCollidersInDog.Count == 0)
        {
            HandContactChanged?.Invoke(HandSide.Right, false);
        }
    }

    // コライダーが無効化・破棄されると OnTriggerExit が来ないことがある
    void FixedUpdate()
    {
        if (!IsHandsTouching)
            return;

        RemoveInactiveColliders(_leftCollidersInDog, HandSide.Left);
        RemoveInactiveColliders(_rightCollidersInDog, HandSide.Right);
    }

    private void RemoveInactiveColliders(HashSet<Collider> colliders, HandSide hand)
    {
        if (colliders.Count == 0)
            return;

        if (IsInactive(targetCollider))
            colliders.Clear();
        else
            colliders.RemoveWhere(col => IsInactive(col));

        if (colliders.Count == 0)
            HandContactChanged?.Invoke(hand, false);
    }

    private static bool IsInactive(Collider col)
    {
        return col == null || !col.enabled || !col.gameObject.activeInHierarchy;
    }

}
