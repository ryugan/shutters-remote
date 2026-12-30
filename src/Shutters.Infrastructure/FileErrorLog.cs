using System;
using System.IO;
using System.Text;
using Shutters.Domain;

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
        private readonly DateTime _startTime;
        private readonly object _lock = new();

        // Different errors since the start, and how many times each one happened.
        private readonly string[] _errors = new string[MaxDifferentErrors];
        private readonly int[] _counts = new int[MaxDifferentErrors];
        private int _errorCount;
        private bool _isLimitReported;
        private bool _isFailureReported;
        private int _startNumber = 1;

        public FileErrorLog(string path, string previousPath, IClock clock, IStatusDisplay display)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _previousPath = previousPath ?? throw new ArgumentNullException(nameof(previousPath));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _startTime = clock.UtcNow;
        }

        public void RecordStart(string version)
        {
            lock (_lock)
            {
                _startNumber = FindLastStartNumber(Read()) + 1;
                Write("DÉMARRAGE " + version);
            }
        }

        public void RecordStop(string reason)
        {
            lock (_lock)
            {
                Write("ARRÊT " + reason);
            }
        }

        public void Record(string origin, Exception error)
        {
            string text = ToOneLine(origin + " : " + error.GetType().FullName + " : " + error.Message + " " + error.StackTrace);

            lock (_lock)
            {
                int index = 0;

                while (index < _errorCount && _errors[index] != text)
                {
                    index++;
                }

                if (index == MaxDifferentErrors)
                {
                    if (!_isLimitReported)
                    {
                        _isLimitReported = true;
                        Write("Trop d'erreurs différentes : les suivantes ne sont plus notées jusqu'au prochain démarrage.");
                    }

                    return;
                }

                if (index == _errorCount)
                {
                    _errors[index] = text;
                    _errorCount++;
                }

                _counts[index]++;

                if (_counts[index] == 1)
                {
                    Write("ERREUR " + text);
                }
                else if (IsPowerOfTen(_counts[index]))
                {
                    Write("ERREUR répétée " + _counts[index].ToString() + " fois : " + text);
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

        /// <summary>Returns an empty text for a file that is absent or cannot be read.</summary>
        private string ReadFile(string path)
        {
            try
            {
                string text = File.Exists(path) ? File.ReadAllText(path) : "";

                // The power may have been cut in the middle of a line.
                return text.Length == 0 || text[text.Length - 1] == '\n' ? text : text + "\n";
            }
            catch (Exception)
            {
                return "";
            }
        }

        private void Write(string text)
        {
            _display.ShowMessage(text);

            try
            {
                long seconds = (_clock.UtcNow - _startTime).Ticks / TimeSpan.TicksPerSecond;
                string line = "#" + _startNumber.ToString() + " +" + seconds.ToString() + "s " + text + "\n";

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
                // A full or broken storage must not stop the shutters.
                if (!_isFailureReported)
                {
                    _isFailureReported = true;
                    _display.ShowMessage("Journal des erreurs inutilisable : " + error.Message);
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
