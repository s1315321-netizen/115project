using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class GameSaveData
{
    public string slotName;
    public string savedAt;
    public string sceneName;
    public float playerX;
    public float playerY;
    public List<string> itemIDs = new List<string>();
    public List<SavedItemData> inventoryItems = new List<SavedItemData>();
    public List<string> collectedPickupIDs = new List<string>();
    public List<string> objectStates = new List<string>();
}

[Serializable]
public class SavedItemData
{
    public string itemID;
    public string itemName;
    public string description;
}

/// <summary>三個本機存檔槽；場景物件以 Inspector 設定的穩定 ID 儲存。</summary>
public class GameSaveSystem : MonoBehaviour
{
    public const int SlotCount = 3;
    public static GameSaveSystem Instance { get; private set; }
    public int ActiveSlot { get; private set; } = -1;
    public float autosaveInterval = 180f;
    private float autosaveTimer;
    private bool restorePending;
    private static string FilePath => Path.Combine(Application.persistentDataPath, "saves.json");

    [Serializable] private class SaveFile { public List<GameSaveData> slots = new List<GameSaveData>(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("GameSaveSystem");
        DontDestroyOnLoad(go);
        go.AddComponent<GameSaveSystem>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy() { if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Update()
    {
        if (ActiveSlot < 0 || !IsGameplayScene(SceneManager.GetActiveScene().name)) return;
        autosaveTimer += Time.unscaledDeltaTime;
        if (autosaveTimer >= autosaveInterval) { autosaveTimer = 0f; SaveActive(); }
    }

    public static bool IsGameplayScene(string scene) => scene != "Game menu" && scene != "MainMenu";

    public List<GameSaveData> GetSlots()
    {
        SaveFile file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        foreach (var slot in file.slots)
        {
            if (slot == null) continue;
            if (slot.itemIDs == null) slot.itemIDs = new List<string>();
            if (slot.inventoryItems == null) slot.inventoryItems = new List<SavedItemData>();
            if (slot.collectedPickupIDs == null) slot.collectedPickupIDs = new List<string>();
            if (slot.objectStates == null) slot.objectStates = new List<string>();
        }
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        return file.slots;
    }

    public int CreateSlot(string name = null)
    {
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        for (int i = 0; i < SlotCount; i++)
        {
            if (file.slots[i] != null) continue;
            file.slots[i] = new GameSaveData { slotName = string.IsNullOrWhiteSpace(name) ? $"存檔 {i + 1}" : name.Trim(), savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss") };
            WriteFile(file);
            ActiveSlot = i;
            return i;
        }
        return -1;
    }

    public void StartNewGameInSlot(int slot)
    {
        if (slot < 0 || slot >= SlotCount) return;
        var slots = GetSlots();
        string name = slots[slot] == null ? $"存檔 {slot + 1}" : slots[slot].slotName;
        slots[slot] = new GameSaveData { slotName = name, savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss") };
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        file.slots[slot] = slots[slot];
        WriteFile(file);
        ActiveSlot = slot;
        autosaveTimer = 0f;
    }

    public int GetLastPlayedSlot()
    {
        var slots = GetSlots();
        int latestSlot = -1;
        DateTime latestSaveTime = DateTime.MinValue;
        for (int i = 0; i < SlotCount; i++)
        {
            GameSaveData slot = slots[i];
            if (slot == null || string.IsNullOrWhiteSpace(slot.sceneName)) continue;
            if (!Application.CanStreamedLevelBeLoaded(slot.sceneName)) continue;

            DateTime savedAt;
            bool hasDate = DateTime.TryParseExact(slot.savedAt, "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out savedAt);
            if (latestSlot < 0 || (hasDate && savedAt > latestSaveTime))
            {
                latestSlot = i;
                latestSaveTime = hasDate ? savedAt : DateTime.MinValue;
            }
        }
        return latestSlot;
    }

    public static string GetStableObjectId(Component component)
    {
        if (component == null) return string.Empty;
        SaveableObject saveable = component.GetComponent<SaveableObject>();
        if (saveable != null && !string.IsNullOrWhiteSpace(saveable.saveID))
            return component.gameObject.scene.name + "/" + saveable.StableSaveID;
        var parts = new Stack<string>();
        Transform current = component.transform;
        while (current != null)
        {
            parts.Push($"{current.name}[{current.GetSiblingIndex()}]");
            current = current.parent;
        }
        return component.gameObject.scene.name + "/" + string.Join("/", parts);
    }

    public void MarkPickupCollected(PickupItem pickup)
    {
        if (pickup == null || ActiveSlot < 0 || ActiveSlot >= SlotCount) return;
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        var data = file.slots[ActiveSlot] ?? new GameSaveData { slotName = $"存檔 {ActiveSlot + 1}" };
        if (data.collectedPickupIDs == null) data.collectedPickupIDs = new List<string>();
        string pickupID = pickup.PersistentSaveID;
        bool newlyCollected = !string.IsNullOrEmpty(pickupID) && !data.collectedPickupIDs.Contains(pickupID);
        if (newlyCollected)
        {
            data.collectedPickupIDs.Add(pickupID);
            if (pickup.itemData != null)
            {
                if (data.itemIDs == null) data.itemIDs = new List<string>();
                if (data.inventoryItems == null) data.inventoryItems = new List<SavedItemData>();
                data.itemIDs.Add(pickup.itemData.itemID);
                data.inventoryItems.Add(new SavedItemData
                {
                    itemID = pickup.itemData.itemID,
                    itemName = pickup.itemData.itemName,
                    description = pickup.itemData.description
                });
            }
        }
        file.slots[ActiveSlot] = data;
        WriteFile(file);
    }

    public bool WasPickupCollected(string pickupID)
    {
        if (string.IsNullOrEmpty(pickupID) || ActiveSlot < 0) return false;
        var slots = GetSlots();
        var data = slots[ActiveSlot];
        return data != null && data.collectedPickupIDs != null && data.collectedPickupIDs.Contains(pickupID);
    }

    public void LoadSlot(int slot)
    {
        var slots = GetSlots();
        if (slot < 0 || slot >= SlotCount || slots[slot] == null) return;
        if (string.IsNullOrEmpty(slots[slot].sceneName))
        {
            return;
        }
        ActiveSlot = slot;
        restorePending = true;
        autosaveTimer = 0f;
        Time.timeScale = 1f;
        slots[slot].savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        file.slots[slot] = slots[slot];
        WriteFile(file);
        SceneManager.LoadScene(slots[slot].sceneName);
    }

    public void RenameSlot(int slot, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        if (slot < 0 || slot >= file.slots.Count || file.slots[slot] == null) return;
        file.slots[slot].slotName = name.Trim();
        WriteFile(file);
    }

    public void DeleteSlot(int slot)
    {
        if (slot < 0 || slot >= SlotCount) return;
        var file = ReadFile();
        if (file.slots == null || slot >= file.slots.Count || file.slots[slot] == null) return;
        file.slots[slot] = null;
        WriteFile(file);
        if (ActiveSlot == slot) ActiveSlot = -1;
    }

    public void SaveActive()
    {
        if (ActiveSlot < 0 || !IsGameplayScene(SceneManager.GetActiveScene().name)) return;
        var file = ReadFile();
        if (file.slots == null) file.slots = new List<GameSaveData>();
        while (file.slots.Count < SlotCount) file.slots.Add(null);
        var data = file.slots[ActiveSlot] ?? new GameSaveData { slotName = $"存檔 {ActiveSlot + 1}" };
        data.sceneName = SceneManager.GetActiveScene().name;
        data.savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) { data.playerX = player.transform.position.x; data.playerY = player.transform.position.y; }
        if (data.itemIDs == null) data.itemIDs = new List<string>();
        if (data.objectStates == null) data.objectStates = new List<string>();
        data.itemIDs.Clear();
        if (data.inventoryItems == null) data.inventoryItems = new List<SavedItemData>();
        data.inventoryItems.Clear();
        if (InventoryManager.Instance != null)
        {
            foreach (Item item in InventoryManager.Instance.items)
            {
                if (item == null) continue;
                data.itemIDs.Add(item.itemID);
                data.inventoryItems.Add(new SavedItemData
                {
                    itemID = item.itemID,
                    itemName = item.itemName,
                    description = item.description
                });
            }
        }
        data.objectStates.Clear();
        foreach (var component in FindObjectsOfType<MonoBehaviour>(true))
        {
            if (!(component is IGameSaveState state)) continue;
            string prefix = "component:" + GetStableObjectId(component) + ":" + component.GetType().Name + "=";
            data.objectStates.Add(prefix + state.CaptureSaveState());
        }
        file.slots[ActiveSlot] = data;
        WriteFile(file);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!restorePending) return;
        restorePending = false;
        StartCoroutine(RestoreAfterSceneStart());
    }

    private System.Collections.IEnumerator RestoreAfterSceneStart()
    {
        yield return null;
        var slots = GetSlots();
        if (ActiveSlot < 0 || slots[ActiveSlot] == null) yield break;
        var data = slots[ActiveSlot];
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) player.transform.position = new Vector3(data.playerX, data.playerY, player.transform.position.z);
        if (InventoryManager.Instance != null) InventoryManager.Instance.RestoreItems(data.itemIDs, data.inventoryItems);
        foreach (var pickup in FindObjectsOfType<PickupItem>(true))
            if (data.collectedPickupIDs != null && data.collectedPickupIDs.Contains(pickup.PersistentSaveID))
                pickup.gameObject.SetActive(false);
        foreach (var component in FindObjectsOfType<MonoBehaviour>(true))
        {
            if (!(component is IGameSaveState state)) continue;
            string prefix = "component:" + GetStableObjectId(component) + ":" + component.GetType().Name + "=";
            string entry = data.objectStates != null ? data.objectStates.Find(value => value.StartsWith(prefix)) : null;
            if (entry != null) state.RestoreSaveState(entry.Substring(prefix.Length));
        }
        // Keep applying states written by the previous explicit SaveableObject format.
        foreach (var legacyObject in FindObjectsOfType<SaveableObject>(true)) legacyObject.ReadFrom(data);
    }

    private void OnApplicationQuit() => SaveActive();

    private SaveFile ReadFile()
    {
        try
        {
            if (!File.Exists(FilePath)) return new SaveFile();
            SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(FilePath)) ?? new SaveFile();
            if (file.slots == null) file.slots = new List<GameSaveData>();
            for (int i = 0; i < file.slots.Count; i++)
                if (IsUninitializedSlot(file.slots[i])) file.slots[i] = null;
            return file;
        }
        catch (Exception e) { Debug.LogWarning($"讀取存檔失敗：{e.Message}"); return new SaveFile(); }
    }

    private static bool IsUninitializedSlot(GameSaveData slot)
    {
        return slot != null
            && string.IsNullOrWhiteSpace(slot.slotName)
            && string.IsNullOrWhiteSpace(slot.savedAt)
            && string.IsNullOrWhiteSpace(slot.sceneName)
            && (slot.itemIDs == null || slot.itemIDs.Count == 0)
            && (slot.inventoryItems == null || slot.inventoryItems.Count == 0)
            && (slot.collectedPickupIDs == null || slot.collectedPickupIDs.Count == 0)
            && (slot.objectStates == null || slot.objectStates.Count == 0);
    }

    private void WriteFile(SaveFile file)
    {
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(file, true)); }
        catch (Exception e) { Debug.LogError($"寫入存檔失敗：{e.Message}"); }
    }
}

