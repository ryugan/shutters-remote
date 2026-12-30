using System;
using Shutters.Application.Dto;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    internal delegate void ShutterOrder(Shutter shutter);

    internal static class GroupCommand
    {
        /// <summary>A shutter that fails is reported and does not stop the others.</summary>
        public static GroupCommandResultDto Send(Shutter[] shutters, ShutterOrder order)
        {
            Shutter[] failed = new Shutter[shutters.Length];
            int failedCount = 0;

            foreach (Shutter shutter in shutters)
            {
                try
                {
                    order(shutter);
                }
                catch (ShutterUnreachableException)
                {
                    failed[failedCount++] = shutter;
                }
                catch (ShutterPositionUnknownException)
                {
                    failed[failedCount++] = shutter;
                }
            }

            Shutter[] reported = new Shutter[failedCount];
            Array.Copy(failed, reported, failedCount);

            return new GroupCommandResultDto(shutters.Length, reported);
        }
    }
}
