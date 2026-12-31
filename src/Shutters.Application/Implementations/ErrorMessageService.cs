using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class ErrorMessageService : IErrorMessageService
    {
        private readonly ISettingsRepository _settings;
        private readonly IDeviceRepository _devices;
        private readonly IErrorTexts _texts;

        public ErrorMessageService(ISettingsRepository settings, IDeviceRepository devices, IErrorTexts texts)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        }

        public string Describe(Exception error)
        {
            if (error is DeviceCommandException commandError)
            {
                // The bus only knows addresses.
                Device? device = _devices.FindById(commandError.DeviceId);
                return GetText(commandError.Code, device == null ? commandError.Subject : device.Name);
            }

            return error is DeviceErrorException expected
                ? GetText(expected.Code, expected.Subject)
                : GetText(ErrorCode.Unexpected, "");
        }

        public string DescribeResult(GroupCommandResultDto result)
        {
            string[] sentences = new string[result.Failures.Length];
            string text = "";
            bool isNoDeviceReachable = Contains(result.Failures, ErrorCode.NoDeviceReachable);

            for (int i = 0; i < sentences.Length; i++)
            {
                sentences[i] = GetText(result.Failures[i].Code, result.Failures[i].Device.Name);

                // A cause common to several devices is said once. When none can be reached, naming each one adds nothing.
                bool isCovered = isNoDeviceReachable && result.Failures[i].Code == ErrorCode.DeviceUnreachable;

                if (!isCovered && !IsAlreadySaid(sentences, i))
                {
                    text += (text.Length == 0 ? "" : " ") + sentences[i];
                }
            }

            return text;
        }

        public string DescribeBlocked(ShutterBlockedEventArgs blocked)
        {
            return _texts.FindBlocked(_settings.Get().Language, blocked)
                ?? _texts.FindBlocked(Language.English, blocked)
                ?? "";
        }

        private static bool Contains(DeviceFailureDto[] failures, ErrorCode code)
        {
            foreach (DeviceFailureDto failure in failures)
            {
                if (failure.Code == code)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Tells whether an earlier failure already gave the same sentence.</summary>
        private static bool IsAlreadySaid(string[] sentences, int index)
        {
            // Not Array.IndexOf: it crashes the runtime on an array of strings that contains null.
            for (int i = 0; i < index; i++)
            {
                if (sentences[i] == sentences[index])
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>English replaces a sentence that is missing in the language of the settings.</summary>
        private string GetText(ErrorCode code, string name)
        {
            return _texts.Find(_settings.Get().Language, code, name)
                ?? _texts.Find(Language.English, code, name)
                ?? _texts.Find(Language.English, ErrorCode.Unexpected, name)
                ?? "";
        }
    }
}
