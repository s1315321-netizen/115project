/// <summary>Implement on scene components whose puzzle state must persist between loads.</summary>
public interface IGameSaveState
{
    string CaptureSaveState();
    void RestoreSaveState(string state);
}
