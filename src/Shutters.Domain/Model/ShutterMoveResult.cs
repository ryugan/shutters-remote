namespace Shutters.Domain.Model
{
    public enum ShutterMoveResult
    {
        InProgress,
        Arrived,

        /// <summary>Still where it was when the order was sent.</summary>
        NeverMoved,

        /// <summary>
        /// Stopped on the way: an obstacle, a fault, or a person who pressed stop on the wall remote. The position
        /// alone does not tell them apart.
        /// </summary>
        StoppedEarly,

        /// <summary>Something else moved the shutter, or the order is too old to explain where it is.</summary>
        Abandoned,
    }
}
