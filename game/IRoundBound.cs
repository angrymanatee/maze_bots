namespace MazeBots;

/// A controller part that needs to know the chase it is in. ChaseGame calls BindRound at the
/// start of every round, because players are recreated while controllers persist.
public interface IRoundBound
{
    void BindRound(ChaseGame game, Player self, Player opponent);
}
