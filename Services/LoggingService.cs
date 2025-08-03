#nullable enable
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FileSearchApp.Services
{
    public enum LogLevel
    {
        Info,
        Warning,
        Error,
        Debug
    }

    public class LogEntry : INotifyPropertyChanged
    {
        private DateTime _timestamp;
        private LogLevel _level;
        private string _message = string.Empty;
        private string _source = string.Empty;

        public DateTime Timestamp
        {
            get => _timestamp;
            set => SetProperty(ref _timestamp, value);
        }

        public LogLevel Level
        {
            get => _level;
            set => SetProperty(ref _level, value);
        }

        public string Message
        {
            get => _message;
            set => SetProperty(ref _message, value);
        }

        public string Source
        {
            get => _source;
            set => SetProperty(ref _source, value);
        }

        public string FormattedMessage => $"[{Timestamp:HH:mm:ss}] {Level}: {Message}";

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }

    public class LoggingService : INotifyPropertyChanged
    {
        private bool _isLogVisible = false;
        private static LoggingService? _instance;
        private static readonly object _lock = new();

        public static LoggingService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new LoggingService();
                    }
                }
                return _instance;
            }
        }

        public ObservableCollection<LogEntry> LogEntries { get; } = new();

        public bool IsLogVisible
        {
            get => _isLogVisible;
            set => SetProperty(ref _isLogVisible, value);
        }

        public void LogInfo(string message, string source = "")
        {
            AddLogEntry(LogLevel.Info, message, source);
        }

        public void LogWarning(string message, string source = "")
        {
            AddLogEntry(LogLevel.Warning, message, source);
        }

        public void LogError(string message, string source = "")
        {
            AddLogEntry(LogLevel.Error, message, source);
        }

        public void LogDebug(string message, string source = "")
        {
            AddLogEntry(LogLevel.Debug, message, source);
        }

        private void AddLogEntry(LogLevel level, string message, string source)
        {
            var entry = new LogEntry
            {
                Timestamp = DateTime.Now,
                Level = level,
                Message = message,
                Source = source
            };

            // Add to UI thread
            if (System.Windows.Application.Current?.Dispatcher != null)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    LogEntries.Add(entry);
                    
                    // Keep only last 1000 entries to prevent memory issues
                    if (LogEntries.Count > 1000)
                    {
                        LogEntries.RemoveAt(0);
                    }
                });
            }
        }

        public void ClearLog()
        {
            LogEntries.Clear();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}
