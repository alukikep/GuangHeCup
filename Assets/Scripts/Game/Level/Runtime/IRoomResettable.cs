namespace Game.Level
{
    /// <summary>
    /// Opt-in contract for objects whose room-local state should return to its initial state.
    /// </summary>
    public interface IRoomResettable
    {
        void ResetRoom();
    }
}
