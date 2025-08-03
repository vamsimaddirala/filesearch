#nullable enable
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using FileSearchApp.Models;
using FileSearchApp.Services;
using Microsoft.Win32;

namespace FileSearchApp.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly FileSearchService _searchService;
        private string _searchPath = string.Empty;
        private string _searchTerm = string.Empty;
        private bool _caseSensitive = false;
        private bool _wholeWord = false;
        private bool _isSearching = false;
        private string _fileTypeFilter = "*.*";
        private bool _useWildcardSearch = false;
        private string _statusMessage = "Ready";
        private int _totalResults = 0;
        private int _totalFiles = 0;
        private int _processedFiles = 0;
        private int _matchedFiles = 0;
        private double _progressPercentage = 0;
        private string _currentFile = string.Empty;
        private SearchResult? _selectedResult = null;
        private CancellationTokenSource? _cancellationTokenSource;

        public MainViewModel()
        {
            _searchService = new FileSearchService();
            SearchResults = new ObservableCollection<SearchResult>();
            
            SearchCommand = new RelayCommand(ExecuteSearchAsyncWrapper, CanExecuteSearch);
            CancelSearchCommand = new RelayCommand(CancelSearch, () => IsSearching);
            BrowseFolderCommand = new RelayCommand(BrowseFolder);
            OpenFileCommand = new RelayCommand<SearchResult>(OpenFile);
            OpenFolderCommand = new RelayCommand<SearchResult>(OpenFolder);
            ClearResultsCommand = new RelayCommand(ClearResults, () => SearchResults.Any());
            ToggleLogCommand = new RelayCommand(ToggleLog);
            ClearLogCommand = new RelayCommand(ClearLog);
        }

        public ObservableCollection<SearchResult> SearchResults { get; }
        
        public LoggingService Logger => LoggingService.Instance;

        public string SearchPath
        {
            get => _searchPath;
            set 
            { 
                Console.WriteLine($"Setting SearchPath to: '{value}'");
                SetProperty(ref _searchPath, value);
            }
        }

        public string SearchTerm
        {
            get => _searchTerm;
            set 
            { 
                Console.WriteLine($"Setting SearchTerm to: '{value}'");
                SetProperty(ref _searchTerm, value);
            }
        }

        public bool CaseSensitive
        {
            get => _caseSensitive;
            set => SetProperty(ref _caseSensitive, value);
        }

        public bool WholeWord
        {
            get => _wholeWord;
            set => SetProperty(ref _wholeWord, value);
        }

        public string FileTypeFilter
        {
            get => _fileTypeFilter;
            set => SetProperty(ref _fileTypeFilter, value);
        }

        public bool UseWildcardSearch
        {
            get => _useWildcardSearch;
            set => SetProperty(ref _useWildcardSearch, value);
        }

        public bool IsSearching
        {
            get => _isSearching;
            set => SetProperty(ref _isSearching, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public int TotalResults
        {
            get => _totalResults;
            set => SetProperty(ref _totalResults, value);
        }

        public int TotalFiles
        {
            get => _totalFiles;
            set => SetProperty(ref _totalFiles, value);
        }

        public int ProcessedFiles
        {
            get => _processedFiles;
            set => SetProperty(ref _processedFiles, value);
        }

        public int MatchedFiles
        {
            get => _matchedFiles;
            set => SetProperty(ref _matchedFiles, value);
        }

        public double ProgressPercentage
        {
            get => _progressPercentage;
            set => SetProperty(ref _progressPercentage, value);
        }

        public string CurrentFile
        {
            get => _currentFile;
            set => SetProperty(ref _currentFile, value);
        }

        public SearchResult? SelectedResult
        {
            get => _selectedResult;
            set => SetProperty(ref _selectedResult, value);
        }

        public ICommand SearchCommand { get; }
        public ICommand CancelSearchCommand { get; }
        public ICommand BrowseFolderCommand { get; }
        public ICommand OpenFileCommand { get; }
        public ICommand OpenFolderCommand { get; }
        public ICommand ClearResultsCommand { get; }
        public ICommand ToggleLogCommand { get; }
        public ICommand ClearLogCommand { get; }

        private bool CanExecuteSearch()
        {
            return !IsSearching && !string.IsNullOrWhiteSpace(SearchPath) && !string.IsNullOrWhiteSpace(SearchTerm);
        }

        private void ExecuteSearchAsyncWrapper()
        {
            _ = ExecuteSearchAsync();
        }

        private async Task ExecuteSearchAsync()
        {
            if (IsSearching) return;

            IsSearching = true;
            SearchResults.Clear();
            TotalResults = 0;
            TotalFiles = 0;
            ProcessedFiles = 0;
            MatchedFiles = 0;
            ProgressPercentage = 0;
            CurrentFile = string.Empty;
            _cancellationTokenSource = new CancellationTokenSource();

            var progress = new Progress<SearchProgress>(searchProgress =>
            {
                TotalFiles = searchProgress.TotalFiles;
                ProcessedFiles = searchProgress.ProcessedFiles;
                MatchedFiles = searchProgress.MatchedFiles;
                ProgressPercentage = searchProgress.PercentComplete;
                CurrentFile = searchProgress.CurrentFile;
                
                // Update status for both file enumeration and file searching phases
                if (searchProgress.IsEnumeratingFiles)
                {
                    StatusMessage = $"Finding files... ({searchProgress.TotalFiles} found)";
                }
                else if (searchProgress.TotalFiles > 0)
                {
                    StatusMessage = $"Searching: {searchProgress.ProcessedFiles}/{searchProgress.TotalFiles} files processed, {searchProgress.MatchedFiles} matches found";
                }
                else
                {
                    StatusMessage = "Initializing search...";
                }
            });

            // Progress for real-time result updates
            var resultProgress = new Progress<SearchResult>(result =>
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() => 
                {
                    SearchResults.Add(result);
                    TotalResults = SearchResults.Count;
                });
            });

            try
            {
                StatusMessage = "Starting search...";
                var results = await _searchService.SearchFilesAsync(
                    SearchPath, 
                    SearchTerm, 
                    CaseSensitive, 
                    WholeWord,
                    FileTypeFilter,
                    UseWildcardSearch,
                    progress, 
                    resultProgress,
                    _cancellationTokenSource.Token);

                // Final result count update (in case not all were added via progress)
                TotalResults = SearchResults.Count;
                StatusMessage = $"Search completed. Found {TotalResults} results.";
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Search cancelled.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Search error: {ex.Message}";
            }
            finally
            {
                IsSearching = false;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }

        private void CancelSearch()
        {
            _cancellationTokenSource?.Cancel();
        }

        private void BrowseFolder()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select any file in the folder you want to search",
                Filter = "All files (*.*)|*.*",
                CheckFileExists = false,
                CheckPathExists = true,
                ValidateNames = false,
                FileName = "Select Folder"
            };

            if (dialog.ShowDialog() == true)
            {
                var selectedPath = Path.GetDirectoryName(dialog.FileName);
                if (!string.IsNullOrEmpty(selectedPath))
                {
                    SearchPath = selectedPath;
                }
            }
        }

        private void OpenFile(SearchResult? result)
        {
            if (result?.FilePath != null && File.Exists(result.FilePath))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = result.FilePath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Cannot open file: {ex.Message}";
                }
            }
        }

        private void OpenFolder(SearchResult? result)
        {
            if (result?.FilePath != null)
            {
                try
                {
                    var folderPath = Path.GetDirectoryName(result.FilePath);
                    if (!string.IsNullOrEmpty(folderPath))
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = "explorer.exe",
                            Arguments = $"/select,\"{result.FilePath}\"",
                            UseShellExecute = true
                        });
                    }
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Cannot open folder: {ex.Message}";
                }
            }
        }

        private void ClearResults()
        {
            SearchResults.Clear();
            TotalResults = 0;
            StatusMessage = "Results cleared.";
        }

        private void ToggleLog()
        {
            Logger.IsLogVisible = !Logger.IsLogVisible;
        }

        private void ClearLog()
        {
            Logger.ClearLog();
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

    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        public void Execute(object? parameter) => _execute();
    }

    public class RelayCommand<T> : ICommand
    {
        private readonly Action<T?> _execute;
        private readonly Func<T?, bool>? _canExecute;

        public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;

        public void Execute(object? parameter) => _execute((T?)parameter);
    }
}
