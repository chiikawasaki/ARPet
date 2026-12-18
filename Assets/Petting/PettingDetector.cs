using System;
using UnityEngine;
using System.Collections;

// 撫で始め・終わり判定を行うクラス
// 出力：PettingStarted, PettingEnded

public enum PettingState
{
    // 待機中
    Idle,
    // 開始判定待ち
    WaitingToStart,
    // 撫でている
    Petting,
    // 終了判定待ち
    WaitingToEnd
}

public class PettingDetector : MonoBehaviour
{
    public event Action PettingStarted;
    // 撫で終わり通知と、撫でた時間も渡してあげる
    // TODO: 撫でた時間の活用
    public event Action<float> PettingEnded;

    // 撫で開始判定を行うまでの時間
    [SerializeField] private float PetStartDelay = 0.5f;
    // 撫で終了判定を行うまでの時間
    [SerializeField] private float PetEndDelay = 1f;

    // 手の接触と離脱を検知するクラス
    [SerializeField] 
    private ContactDetector contactDetector;

    private PettingState _currentState = PettingState.Idle;

    private float _pettingStartTime = 0f;

    private float _pettingEndTime = 0f;

    // 開始遅延 (0.5秒)を管理するもの
    private Coroutine _startDelayCoroutine;
    // 終了遅延 (1秒)を管理するもの
    private Coroutine _endDelayCoroutine;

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
        if(isTouching)
        {
            OnTouchStart();
        }
        else if (!contactDetector.IsHandsTouching)
        {
            OnTouchEnd();
        }
    }

    private void OnTouchStart()
    {
        // 既存の終了遅延があれば停止
        // 撫でている途中に前の記録で離れたとされないようにする
        if (_currentState == PettingState.WaitingToEnd)
        {
            StopCoroutine(_endDelayCoroutine);
            _pettingEndTime = 0f;
            _currentState = PettingState.Petting;
            return;
        }
        if(_currentState == PettingState.Idle)
        {
            _currentState = PettingState.WaitingToStart;
            // コルーチン開始
            _startDelayCoroutine = StartCoroutine(WaitPettingStart());
        }
    }

    private void OnTouchEnd()
    {   
        // 開始遅延があれば停止
        if (_currentState == PettingState.WaitingToStart)
        {
            StopCoroutine(_startDelayCoroutine);
            _currentState = PettingState.Idle;
            return;
        }
        if(_currentState == PettingState.Petting)
        {
            _currentState = PettingState.WaitingToEnd;
            _pettingEndTime = Time.time;
            _endDelayCoroutine = StartCoroutine(WaitPettingEnd());
        }
    }
    
    private IEnumerator WaitPettingStart()
    {
        yield return new WaitForSeconds(PetStartDelay);

        if(contactDetector.IsHandsTouching)
        {
            _pettingStartTime = Time.time;
            _currentState = PettingState.Petting;
            PettingStarted?.Invoke();
        }
    }

    private IEnumerator WaitPettingEnd()
    {
        yield return new WaitForSeconds(PetEndDelay);

        if(!contactDetector.IsHandsTouching)
        {
            _currentState = PettingState.Idle;
            PettingEnded?.Invoke(_pettingEndTime - _pettingStartTime);
        }
    }

    private void OnDisable()
    {
        if (contactDetector != null)
        {
            contactDetector.HandContactChanged -= OnHandContactChanged;
        }
        StopAllCoroutines();
        _startDelayCoroutine = null;
        _endDelayCoroutine = null;
        _currentState = PettingState.Idle;
        _pettingStartTime = 0f;
        _pettingEndTime = 0f;
    }
}