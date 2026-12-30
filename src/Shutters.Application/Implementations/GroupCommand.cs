using System;
using Shutters.Application.Dto;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    internal delegate void ShutterOrder(Shutter shutter);

    internal static class GroupCommand
    {
        /// <summary>An unreachable shutter is reported and does not stop the others.</summary>
        public static GroupCommandResultDto Send(Shutter[] shutters, ShutterOrder order)
        {
            Shutter[] unreachable = new Shutter[shutters.Length];
            int unreachableCount = 0;

            foreach (Shutter shutter in shutters)
            {
                try
                {
                    order(shutter);
                }
                catch (ShutterUnreachableException)
                {
                    unreachable[unreachableCount++] = shutter;
                }
            }

            Shutter[] reported = new Shutter[unreachableCount];
            Array.Copy(unreachable, reported, unreachableCount);

            return new GroupCommandResultDto(shutters.Length, reported);
        }
    }
}
