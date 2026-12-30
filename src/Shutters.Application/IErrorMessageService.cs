using System;
using Shutters.Application.Dto;

namespace Shutters.Application
{
    /// <summary>Explains failures to the user, in the language of the settings.</summary>
    public interface IErrorMessageService
    {
        string Describe(Exception error);

        /// <summary>Empty when every shutter took the order.</summary>
        string DescribeResult(GroupCommandResultDto result);

        string DescribeBlocked(ShutterBlockedEventArgs blocked);
    }
}
