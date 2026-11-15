using UnityEngine;

public class PickupItem : Interactable, IGameSaveState
{
    [Tooltip("留空時以場景階層路徑自動識別；動態生成物件請指定固定 ID")]
    public string persistentSaveID;
    [Header("--- 道具資料 ---")]
    public Item itemData;

    [Header("--- 提示文字設定 ---")]
    public string interactMessage = "按 E 拾取";

    public string PersistentSaveID => string.IsNullOrWhiteSpace(persistentSaveID)
        ? GameSaveSystem.GetStableObjectId(this)
        : persistentSaveID;

    public string CaptureSaveState() => gameObject.activeSelf ? "1" : "0";

    public void RestoreSaveState(string state)
    {
        gameObject.SetActive(state == "1");
    }

    // 當玩家靠近並按下 E 鍵時觸發
    public override void Interact()
    {
        if (itemData != null && InventoryManager.Instance != null)
        {
            GameSaveSystem.Instance?.MarkPickupCollected(this);
            InventoryManager.Instance.AddItem(itemData);
            gameObject.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[PickupItem] 缺少 itemData 或 InventoryManager.Instance 不存在！");
        }
    }
}
