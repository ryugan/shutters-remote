using System;
using System.Text;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>
    /// Drives the shutters through the Zigbee module. One thread reads the link and never sends a request, since it
    /// is the only one that can receive the answer. Another keeps the dialogue open and reads the shutters again
    /// after a restart. A subscriber to <see cref="StateChanged"/> must not call the bus.
    /// </summary>
    public sealed class UartShutterBus : IShutterBus, IDisposable
    {
        private const string ProtocolVersion = "1";
        private const int MaxRequestNumber = 255;

        private readonly IByteLink _link;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly ZigbeeModuleLinkOptions _options;
        private readonly ShutterId[] _ids;
        private readonly ShutterState?[] _lastStates;

        // Shutters that failed since the last word from any of them.
        private readonly bool[] _isUnreachable;

        // One request at a time: held from the sending to the answer.
        private readonly object _requestLock = new();
        private readonly AutoResetEvent _replied = new(false);
        private readonly AutoResetEvent _wake = new(false);

        // Protects the fields below, shared by the threads. Never held while waiting.
        private readonly object _stateLock = new();
        private ZigbeeModuleRequest? _pending;
        private bool _isReady;
        private bool _hasNetwork;
        private bool _mustReadAll = true;
        private bool _isDisposed;
        private int _lastNumber;
        private string _lastReport = "";

        public UartShutterBus(IByteLink link, IShutterRepository shutters, IStatusDisplay display, IErrorLog errors, ZigbeeModuleLinkOptions options)
        {
            if (shutters == null)
            {
                throw new ArgumentNullException(nameof(shutters));
            }

            _link = link ?? throw new ArgumentNullException(nameof(link));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _errors = errors ?? throw new ArgumentNullException(nameof(errors));
            _options = options ?? throw new ArgumentNullException(nameof(options));

            Shutter[] configured = shutters.GetAll();
            _ids = new ShutterId[configured.Length];
            _lastStates = new ShutterState?[configured.Length];
            _isUnreachable = new bool[configured.Length];

            for (int i = 0; i < _ids.Length; i++)
            {
                _ids[i] = configured[i].Id;
            }
        }

        public event ShutterStateChangedHandler? StateChanged;

        /// <summary>Call it once, after subscribing to <see cref="StateChanged"/>.</summary>
        public void Start()
        {
            new Thread(ReadLink).Start();
            new Thread(KeepDialogueOpen).Start();
        }

        public void Dispose()
        {
            _isDisposed = true;
            _wake.Set();
        }

        public void Open(ShutterId id)
        {
            ExecuteForUser("OPEN", "OK", id);
        }

        public void Close(ShutterId id)
        {
            ExecuteForUser("CLOSE", "OK", id);
        }

        public void Stop(ShutterId id)
        {
            ExecuteForUser("STOP", "OK", id);
        }

        public void GoTo(ShutterId id, Position motorPosition)
        {
            ExecuteForUser("GOTO", "OK", id, " " + motorPosition.Percent.ToString());
        }

        public ShutterState ReadState(ShutterId id)
        {
            ExecuteForUser("READ", "VALUE", id);

            // Kept by the reading thread, which may already have received something newer than the answer.
            lock (_stateLock)
            {
                int index = IndexOf(id);
                ShutterState? state = index < 0 ? null : _lastStates[index];

                return state ?? ShutterState.WithUnknownPosition(ShutterMovement.Unknown);
            }
        }

        /// <summary>
        /// Tells one silent shutter from a radio that reaches none. The first readings after a start do not come
        /// here: the module answers them before it knows the motors.
        /// </summary>
        private void ExecuteForUser(string type, string replyType, ShutterId id, string argument = "")
        {
            try
            {
                Execute(type, replyType, id, argument);
            }
            catch (ShutterCommandException error)
            {
                if (error.Code == ErrorCode.ShutterUnreachable && IsNoneReachableAfter(id))
                {
                    throw new ShutterCommandException(ErrorCode.NoShutterReachable, id);
                }

                throw;
            }
        }

        private bool IsNoneReachableAfter(ShutterId id)
        {
            lock (_stateLock)
            {
                int index = IndexOf(id);

                if (index >= 0)
                {
                    _isUnreachable[index] = true;
                }

                foreach (bool isUnreachable in _isUnreachable)
                {
                    if (!isUnreachable)
                    {
                        return false;
                    }
                }

                // With a single shutter, nothing tells the radio from the shutter.
                return _isUnreachable.Length > 1;
            }
        }

        /// <summary>A shutter was heard, so the radio works. Only with the state lock.</summary>
        private void ForgetUnreachable()
        {
            for (int i = 0; i < _isUnreachable.Length; i++)
            {
                _isUnreachable[i] = false;
            }
        }

        private void Execute(string type, string replyType, ShutterId id, string argument = "")
        {
            ZigbeeModuleRequest request;

            lock (_requestLock)
            {
                if (!_isReady)
                {
                    throw new ShutterCommandException(ErrorCode.ModuleUnreachable, id);
                }

                // The address of the protocol has no "0x".
                request = Send(type, replyType, id.ToString().Substring(2) + argument, id, _options.ReplyTimeout);

                if (!request.HasReply)
                {
                    // Never sent again: carried out late, it could contradict the wall remote. The module says
                    // whether it is still there, so that the next shutters of a group do not wait for nothing.
                    bool isModuleThere = TryHello();

                    // The module may have restarted without being heard. A lost reading does not ask for all of them
                    // again, or a bad link would never stop reading.
                    if (type != "READ")
                    {
                        AskToReadAll();
                    }

                    _wake.Set();

                    throw new ShutterCommandException(
                        isModuleThere ? ErrorCode.ShutterUnreachable : ErrorCode.ModuleUnreachable,
                        id);
                }
            }

            if (request.IsRefused)
            {
                throw new ShutterCommandException(request.Error, id);
            }
        }

        /// <summary>Only with the request lock.</summary>
        private bool TryHello()
        {
            lock (_stateLock)
            {
                _isReady = false;
            }

            ZigbeeModuleRequest request = Send("HELLO", "READY", ProtocolVersion, null, _options.HelloTimeout);

            if (_isReady)
            {
                return true;
            }

            if (!request.HasReply)
            {
                Report("Module Zigbee : pas de réponse.");
            }

            AskToReadAll();
            return false;
        }

        private void AskToReadAll()
        {
            lock (_stateLock)
            {
                _mustReadAll = true;
            }
        }

        /// <summary>Only with the request lock.</summary>
        private ZigbeeModuleRequest Send(string type, string replyType, string arguments, ShutterId? id, int timeout)
        {
            _lastNumber = _lastNumber == MaxRequestNumber ? 1 : _lastNumber + 1;
            ZigbeeModuleRequest request = new(_lastNumber, replyType, id);

            lock (_stateLock)
            {
                _replied.Reset();
                _pending = request;
            }

            string content = type + " " + request.Number.ToString() + " " + arguments;
            byte[] frame = Encoding.UTF8.GetBytes(ZigbeeModuleFrame.Encode(content));

            try
            {
                _link.Write(frame);
                _replied.WaitOne(timeout, false);
            }
            catch (Exception)
            {
                // A serial port throws several types when the cable or the module is missing: it is a silence.
            }

            lock (_stateLock)
            {
                _pending = null;
            }

            return request;
        }

        private void KeepDialogueOpen()
        {
            while (!_isDisposed)
            {
                try
                {
                    KeepDialogueOpenOnce();
                }
                catch (Exception error)
                {
                    // Without this thread, the module would never be found again.
                    _errors.Record("Dialogue avec le module Zigbee", error);
                    _wake.WaitOne(_options.RetryDelay, false);
                }
            }
        }

        private void KeepDialogueOpenOnce()
        {
            if (!_isReady)
            {
                lock (_requestLock)
                {
                    if (!_isReady)
                    {
                        TryHello();
                    }
                }
            }

            if (!_isReady)
            {
                _wake.WaitOne(_options.RetryDelay, false);
            }
            else if (TakeMustReadAll())
            {
                ReadAll();
            }
            else
            {
                _wake.WaitOne();
            }
        }

        private bool TakeMustReadAll()
        {
            lock (_stateLock)
            {
                bool mustReadAll = _mustReadAll && _hasNetwork;

                if (mustReadAll)
                {
                    _mustReadAll = false;
                }

                return mustReadAll;
            }
        }

        private void ReadAll()
        {
            foreach (ShutterId id in _ids)
            {
                if (_isDisposed || !_isReady || _mustReadAll)
                {
                    return;
                }

                try
                {
                    Execute("READ", "VALUE", id);
                }
                catch (ShutterCommandException)
                {
                    // The module watches this shutter anyway, and will signal its state once it has it.
                }
            }
        }

        private void ReadLink()
        {
            ZigbeeModuleFrameReader reader = new();
            byte[] buffer = new byte[ZigbeeModuleFrame.MaxLength];
            int meaninglessCount = 0;
            int reportedCount = 0;
            bool isErrorReported = false;

            while (!_isDisposed)
            {
                try
                {
                    int count = _link.Read(buffer);
                    isErrorReported = false;

                    for (int i = 0; i < count; i++)
                    {
                        string? content = reader.Add(buffer[i]);

                        if (content != null && !TryHandleOrRecord(content.Split(' ')))
                        {
                            meaninglessCount++;
                        }
                    }

                    int ignoredCount = reader.IgnoredCount + meaninglessCount;

                    if (ignoredCount != reportedCount)
                    {
                        reportedCount = ignoredCount;
                        _display.ShowMessage("Trames ignorées : " + ignoredCount.ToString() + ".");
                    }
                }
                catch (Exception error)
                {
                    // This thread has to survive an unplugged cable, or nothing would ever be received again.
                    if (!isErrorReported)
                    {
                        isErrorReported = true;
                        _display.ShowMessage("Liaison avec le module Zigbee en erreur : " + error.Message);
                    }

                    Thread.Sleep(_options.RetryDelay);
                }
            }
        }

        /// <summary>A bug is recorded here, so that it is not taken for a problem of the wire.</summary>
        private bool TryHandleOrRecord(string[] fields)
        {
            try
            {
                return TryHandle(fields);
            }
            catch (Exception error)
            {
                _errors.Record("Lecture du module Zigbee", error);
                return true;
            }
        }

        /// <summary>Returns false when the frame does not respect the protocol.</summary>
        private bool TryHandle(string[] fields)
        {
            switch (fields[0])
            {
                case "BOOT":
                    return fields.Length == 1 && HandleBoot();
                case "NET":
                    return fields.Length == 2 && ZigbeeModuleFields.IsNetwork(fields[1]) && HandleNetwork(fields[1]);
                case "STATE":
                    return fields.Length == 4 && TryHandleState(fields);
                case "READY":
                    return fields.Length == 4 && TryHandleReady(fields);
                case "OK":
                    return fields.Length == 2 && TryHandleReply(fields, null);
                case "VALUE":
                    return fields.Length == 4
                        && ZigbeeModuleFields.TryReadState(fields[2], fields[3], out ShutterState? state)
                        && TryHandleReply(fields, state);
                case "ERR":
                    return (fields.Length == 3 || fields.Length == 4) && TryHandleReply(fields, null);
                default:
                    // A later version may add types.
                    return true;
            }
        }

        private bool HandleBoot()
        {
            lock (_stateLock)
            {
                _isReady = false;
                _mustReadAll = true;
                ForgetUnreachable();

                // A module that has just started still has to read the HELLO that is waiting for it.
                if (_pending != null && _pending.ReplyType != "READY")
                {
                    _pending = null;
                    _replied.Set();
                }
            }

            _wake.Set();
            return true;
        }

        private bool HandleNetwork(string network)
        {
            lock (_stateLock)
            {
                _hasNetwork = network != ZigbeeModuleFields.NoNetwork;
                _mustReadAll = true;
            }

            Report("Module Zigbee connecté, " + (_hasNetwork ? "réseau " + network : "aucun réseau") + ".");
            _wake.Set();
            return true;
        }

        private bool TryHandleState(string[] fields)
        {
            if (!ZigbeeModuleFields.TryReadAddress(fields[1], out ShutterId? id)
                || !ZigbeeModuleFields.TryReadState(fields[2], fields[3], out ShutterState? state))
            {
                return false;
            }

            KeepState(id!, state!);
            StateChanged?.Invoke(this, new ShutterStateChangedEventArgs(id!, state!));
            return true;
        }

        private bool TryHandleReady(string[] fields)
        {
            if (!ZigbeeModuleFields.TryReadRequestNumber(fields[1], out int number) || !ZigbeeModuleFields.IsNetwork(fields[3]))
            {
                return false;
            }

            bool isSupported = fields[2] == ProtocolVersion;

            lock (_stateLock)
            {
                if (_pending == null || _pending.Number != number || _pending.ReplyType != "READY")
                {
                    return true;
                }

                _hasNetwork = fields[3] != ZigbeeModuleFields.NoNetwork;
                _isReady = isSupported;
                _pending.HasReply = true;
                _pending = null;
                _replied.Set();
            }

            Report(isSupported
                ? "Module Zigbee connecté, " + (_hasNetwork ? "réseau " + fields[3] : "aucun réseau") + "."
                : "Module Zigbee : protocole " + fields[2] + " non pris en charge, attendu " + ProtocolVersion + ".");
            return true;
        }

        private bool TryHandleReply(string[] fields, ShutterState? state)
        {
            if (!ZigbeeModuleFields.TryReadRequestNumber(fields[1], out int number))
            {
                return false;
            }

            ShutterId? id;

            lock (_stateLock)
            {
                // The answer to a request that is no longer waiting for it.
                if (_pending == null || _pending.Number != number)
                {
                    return true;
                }

                bool isRefused = fields[0] == "ERR";

                if (!isRefused && _pending.ReplyType != fields[0])
                {
                    return false;
                }

                id = _pending.ShutterId;

                if (state != null && id != null)
                {
                    KeepState(id, state);
                }

                // A refusal with a Zigbee status comes from the motor, without one from the module.
                if (!isRefused || fields.Length == 4)
                {
                    ForgetUnreachable();
                }

                _pending.IsRefused = isRefused;
                _pending.Error = isRefused ? ZigbeeModuleFields.ReadError(fields) : ErrorCode.Unexpected;
                _pending.HasReply = true;
                _pending = null;
                _replied.Set();
            }

            // Signalled by this thread, so that states always come in the order the module sent them.
            if (state != null && id != null)
            {
                StateChanged?.Invoke(this, new ShutterStateChangedEventArgs(id, state));
            }

            return true;
        }

        private void KeepState(ShutterId id, ShutterState state)
        {
            lock (_stateLock)
            {
                ForgetUnreachable();
                int index = IndexOf(id);

                if (index >= 0)
                {
                    _lastStates[index] = state;
                }
            }
        }

        private int IndexOf(ShutterId id)
        {
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_ids[i].Equals(id))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Says something once, not at every try.</summary>
        private void Report(string message)
        {
            lock (_stateLock)
            {
                if (message == _lastReport)
                {
                    return;
                }

                _lastReport = message;
            }

            _display.ShowMessage(message);
        }
    }
}
