using System;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>A shutter that stopped before the position it was asked for. Both positions are real openings.</summary>
    public class ShutterBlockedEventArgs : EventArgs
    {
        public ShutterBlockedEventArgs(Shutter shutter, Position target, Position stoppedAt, bool hasMoved)
        {
            Shutter = shutter;
            Target = target;
            StoppedAt = stoppedAt;
            HasMoved = hasMoved;
        }

        public Shutter Shutter { get; }

        public Position Target { get; }

        public Position StoppedAt { get; }

        /// <summary>False when the shutter is still where it was before the order.</summary>
        public bool HasMoved { get; }
    }
}
