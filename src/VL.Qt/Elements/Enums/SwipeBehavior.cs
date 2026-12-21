namespace VL.Qt.Elements
{
    /// <summary>What a SwipeDelegate does when a swipe is completed.</summary>
    public enum SwipeBehavior
    {
        /// <summary>The row stays open and shows the action until Close or until the user swipes back.</summary>
        StayOpen = 0,
        /// <summary>The row closes by itself right after the action was reported.</summary>
        CloseAfterAction = 1,
    }
}
