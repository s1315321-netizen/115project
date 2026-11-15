using UnityEngine;

/// <summary>掛在需要保存啟用狀態的謎題、門或拾取物件上，並填入唯一 ID。</summary>
public class SaveableObject : MonoBehaviour, IGameSaveState
{
    public string saveID;

    private string StableID => string.IsNullOrWhiteSpace(saveID) ? GameSaveSystem.GetStableObjectId(this) : saveID;
    public string StableSaveID => StableID;

    public string CaptureSaveState() => gameObject.activeSelf ? "1" : "0";

    public void RestoreSaveState(string state) => gameObject.SetActive(state == "1");

    public void WriteTo(GameSaveData data)
    {
        if (string.IsNullOrWhiteSpace(StableID)) return;
        string value = gameObject.activeSelf ? "1" : "0";
        string prefix = "object:" + StableID + "=";
        data.objectStates.RemoveAll(x => x.StartsWith(prefix));
        data.objectStates.Add(prefix + value);
    }

    public void ReadFrom(GameSaveData data)
    {
        if (string.IsNullOrWhiteSpace(StableID) || data.objectStates == null) return;
        string prefix = "object:" + StableID + "=";
        string entry = data.objectStates.Find(x => x.StartsWith(prefix));
        if (entry != null) gameObject.SetActive(entry.Substring(prefix.Length) == "1");
    }
}
