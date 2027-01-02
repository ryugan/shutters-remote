using System;
using System.IO;
using System.Text;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Error log in two files of 8 KB at most: when the current one is full, it replaces the previous one. Few
    /// writes, because the memory of the device wears out.
    /// </summary>
    public sealed class FileErrorLog : IErrorLog
    {
        private const int MaxFileBytes = 8 * 1024;
        private const int MaxTextLength = 600;
        private const int MaxDifferentErrors = 16;

        private readonly string _path;
        private readonly string _previousPath;
        private readonly IClock _clock;
        private readonly IStatusDisplay _display;
        private readonly TimeSpan _startTime;
        private readonly object _lock = new();

        // Different errors since the start, and how many times each one happened.
        private readonly string[] _errors = new string[MaxDifferentErrors];
        private readonly int[] _counts = new int[MaxDifferentErrors];
        private int _errorCount;
        private bool _isLimitReported;
        private bool _isFailureReported;
        private bool _isReadFailureReported;
        private int _startNumber = 1;

        public FileErrorLog(string path, string previousPath, IClock clock, IStatusDisplay display)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _previousPath = previousPath ?? throw new ArgumentNullException(nameof(previousPath));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _startTime = clock.Uptime;
        }

        public void RecordStart(string version)
        {
            lock (_lock)
            {
                DeleteIfOversized(_previousPath);
                DeleteIfOversized(_path);
                _startNumber = FindLastStartNumber(Read()) + 1;
                Write(LogLevel.Information, nameof(FileErrorLog), "DÉMARRAGE " + version);
            }
        }

        public void RecordStop(LogLevel level, string reason)
        {
            lock (_lock)
            {
                Write(level, nameof(FileErrorLog), "ARRÊT " + reason);
            }
        }

        public void Record(string source, Exception error)
        {
            string text = ToOneLine(error.GetType().FullName + " : " + error.Message + " " + error.StackTrace);

            string key = source + " " + text;

            lock (_lock)
            {
                int index = 0;

                while (index < _errorCount && _errors[index] != key)
                {
                    index++;
                }

                if (index == MaxDifferentErrors)
                {
                    if (!_isLimitReported)
                    {
                        _isLimitReported = true;
                        Write(
                            LogLevel.Warning,
                            nameof(FileErrorLog),
                            "Trop d'erreurs différentes : les suivantes ne sont plus notées jusqu'au prochain démarrage.");
                    }

                    return;
                }

                if (index == _errorCount)
                {
                    _errors[index] = key;
                    _errorCount++;
                }

                _counts[index]++;

                if (_counts[index] == 1)
                {
                    Write(LogLevel.Error, source, text);
                }
                else if (IsPowerOfTen(_counts[index]))
                {
                    Write(LogLevel.Error, source, "Répétée " + _counts[index].ToString() + " fois : " + text);
                }
            }
        }

        public string Read()
        {
            lock (_lock)
            {
                return ReadFile(_previousPath) + ReadFile(_path);
            }
        }

        private static bool IsPowerOfTen(int count)
        {
            while (count % 10 == 0)
            {
                count /= 10;
            }

            return count == 1;
        }

        private static string ToOneLine(string text)
        {
            char[] line = new char[text.Length < MaxTextLength ? text.Length : MaxTextLength];

            for (int i = 0; i < line.Length; i++)
            {
                line[i] = text[i] < ' ' ? ' ' : text[i];
            }

            return new string(line);
        }

        /// <summary>Returns 0 when there is no start in the text.</summary>
        private static int FindLastStartNumber(string text)
        {
            string[] lines = text.Split('\n');

            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i];
                int end = line.IndexOf(' ');

                if (end > 1 && line[0] == '#' && int.TryParse(line.Substring(1, end - 1), out int number))
                {
                    return number;
                }
            }

            return 0;
        }

        /// <summary>Returns an empty text for a file that is absent, or that cannot be read: this is then said once.</summary>
        private string ReadFile(string path)
        {
            try
            {
                return File.Exists(path) ? Decode(File.ReadAllBytes(path)) : "";
            }
            catch (Exception error)
            {
                if (!_isReadFailureReported)
                {
                    _isReadFailureReported = true;
                    _display.ShowMessage(
                        LogLevel.Error,
                        nameof(FileErrorLog),
                        "Journal des erreurs illisible, considéré comme vide : " + path + " : " + error.Message);
                }

                return "";
            }
        }

        /// <summary>
        /// Reads what is left of a file that may have been cut by a power failure, or saved on a PC with other line
        /// ends or another encoding. Any end of line gives one line feed, and the empty lines are dropped. Lines added
        /// in UTF-8 after another encoding are read as well, because each character is looked at on its own.
        /// </summary>
        private static string Decode(byte[] bytes)
        {
            char[] text = new char[bytes.Length + 1];
            int length = 0;
            int i = 0;

            while (i < bytes.Length)
            {
                int size = GetUtf8Size(bytes, i);
                char character = size == 1 ? (char)bytes[i] : DecodeUtf8(bytes, i, size);
                i += size;

                if (character == '\r' || character == '\n')
                {
                    if (length > 0 && text[length - 1] != '\n')
                    {
                        text[length++] = '\n';
                    }
                }
                else if (character != 0 && character != 0xFE && character != 0xFF && character != 0xFEFF)
                {
                    // Left out: the zeros of UTF-16 and the marks at the start of the file.
                    text[length++] = character;
                }
            }

            if (length > 0 && text[length - 1] != '\n')
            {
                text[length++] = '\n';
            }

            return new string(text, 0, length);
        }

        /// <summary>Returns 1 for a byte that does not start a UTF-8 character: it is then read as an ANSI one.</summary>
        private static int GetUtf8Size(byte[] bytes, int index)
        {
            byte first = bytes[index];
            int size = first >= 0xC2 && first < 0xE0 ? 2 : first >= 0xE0 && first < 0xF0 ? 3 : 1;

            for (int i = 1; i < size; i++)
            {
                if (index + i >= bytes.Length || (bytes[index + i] & 0xC0) != 0x80)
                {
                    return 1;
                }
            }

            return size;
        }

        private static char DecodeUtf8(byte[] bytes, int index, int size)
        {
            return size == 2
                ? (char)(((bytes[index] & 0x1F) << 6) | (bytes[index + 1] & 0x3F))
                : (char)(((bytes[index] & 0x0F) << 12) | ((bytes[index + 1] & 0x3F) << 6) | (bytes[index + 2] & 0x3F));
        }

        /// <summary>This code never writes such a file, and reading it could exhaust the memory.</summary>
        private static void DeleteIfOversized(string path)
        {
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > MaxFileBytes)
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // The next write reports that the log cannot be used.
            }
        }

        private void Write(LogLevel level, string source, string text)
        {
            _display.ShowMessage(level, source, text);

            try
            {
                // The number of the start comes first, because the elapsed time begins again at each one.
                string line = "#" + _startNumber.ToString() + " "
                    + TraceLine.Format(_clock.Uptime - _startTime, _clock.UtcNow, level, source, text) + "\n";

                if (IsLastLineCut())
                {
                    line = "\n" + line;
                }

                byte[] bytes = Encoding.UTF8.GetBytes(line);

                if (File.Exists(_path) && new FileInfo(_path).Length + bytes.Length > MaxFileBytes)
                {
                    File.Delete(_previousPath);
                    File.Move(_path, _previousPath);
                }

                File.AppendAllText(_path, line);
            }
            catch (Exception error)
            {
                // A full or broken storage must not stop the devices.
                if (!_isFailureReported)
                {
                    _isFailureReported = true;
                    _display.ShowMessage(LogLevel.Error, nameof(FileErrorLog), "Journal des erreurs inutilisable : " + error.Message);
                }
            }
        }

        private bool IsLastLineCut()
        {
            if (!File.Exists(_path))
            {
                return false;
            }

            using (FileStream file = new(_path, FileMode.Open, FileAccess.Read))
            {
                if (file.Length == 0)
                {
                    return false;
                }

                file.Seek(-1, SeekOrigin.End);
                return file.ReadByte() != '\n';
            }
        }
    }
}
