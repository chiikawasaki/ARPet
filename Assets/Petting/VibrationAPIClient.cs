using UnityEngine;
using UnityEngine.Networking;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Collections;

public class VibrationAPIClient : MonoBehaviour
{
    // ========================================================================
    // AI Settings
    // ========================================================================
    [Header("use AI")]
    public bool useAI = true;
    [Tooltip("振動選択APIエンドポイント")]
    public string vibrationApiUrl = "http://localhost:8000/pet/vibration";
    [Tooltip("ペットID")]
    public string petId = "7e6c3bc4-c2bc-4a56-85a8-46cbcdd8acb2";
    // リクエストの型
    // クラスをシリアライズ可能にする
    [System.Serializable]
    public class VibrationRequest
    {
        public string pet_id;
    }

    // レスポンスの型
    [System.Serializable]
    public class VibrationResponse
    {
        public string vibration_pattern;
        public string comment;
    }

    // コールバック関数を引数にもつエミュレーター
    public virtual IEnumerator RequestAndPlayVibration(
        Action<VibrationResponse> onSuccess,
        Action<string> onError
    )
    {
        // インスタンスを作成
        var body = new VibrationRequest { pet_id = petId };
        // Jsonに変換
        string json = JsonUtility.ToJson(body);
        // HTTPリクエストを作成
        using(UnityWebRequest request = UnityWebRequest.Post(
            vibrationApiUrl,
            json,
            "application/json"
            ))
        {
             yield return request.SendWebRequest();
            // エラーが起きた時、onErrorを呼び出し、request.errorを引数に渡す
            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(request.error);
                yield break;
            }
            // Jsonをデシリアライズ
            var response =
                JsonUtility.FromJson<VibrationResponse>(
                request.downloadHandler.text);
            // 成功した時、onSuccessを呼び出し、responseを引数に渡す
            onSuccess?.Invoke(response);
        }
    }
}
