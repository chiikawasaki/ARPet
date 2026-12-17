
using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using Oculus.Haptics;

public class HapticExperiment : MonoBehaviour
{
    [SerializeField] private HapticClip[] clips;

    private HapticClipPlayer player;
    private int lastId = -1;

    private string url =
        "http://127.0.0.1:8001/command";

    [System.Serializable]
    public class Command
    {
        public int id;
        public int clip_id;
    }

    void Start()
    {
        StartCoroutine(PollCommand());
    }

    IEnumerator PollCommand()
    {
        while (true)
        {
            using (UnityWebRequest request =
                UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();

                if (request.result ==
                    UnityWebRequest.Result.Success)
                {
                    Command command =
                        JsonUtility.FromJson<Command>(
                            request.downloadHandler.text);

                    if (lastId == -1)
                    {
                        lastId = command.id;
                    }
                    else if (command.id != lastId)
                    {
                        lastId = command.id;
                        PlayHaptic(command.clip_id);
                    }
                }
                else
                {
                    Debug.LogWarning(request.error);
                }
            }

            yield return new WaitForSecondsRealtime(0.2f);
        }
    }

    void PlayHaptic(int clipId)
    {
        int index = clipId - 1;

        if (index < 0 || index >= clips.Length)
            return;

        if (clips[index] == null)
            return;

        player?.Stop();
        player?.Dispose();

        player = new HapticClipPlayer(clips[index]);
        player.Play(Controller.Both);

        Debug.Log("MyLog 振動再生: " + clipId);
    }

    void OnDestroy()
    {
        player?.Dispose();
    }
}
