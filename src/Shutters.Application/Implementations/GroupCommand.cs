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
            ShutterFailureDto[] failures = new ShutterFailureDto[shutters.Length];
            int failureCount = 0;

            foreach (Shutter shutter in shutters)
            {
                try
                {
                    order(shutter);
                }
                catch (ShutterErrorException error)
                {
                    failures[failureCount++] = new ShutterFailureDto(shutter, error.Code);
                }
            }

            ShutterFailureDto[] reported = new ShutterFailureDto[failureCount];
            Array.Copy(failures, reported, failureCount);

            return new GroupCommandResultDto(shutters.Length, reported);
        }
    }
}
