#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DocumentFormat.OpenXml.Presentation;
using OfficeOpenXml;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using FileSearchApp.Models;
using IOPath = System.IO.Path;

namespace FileSearchApp.Services
{
    public class SearchProgress
    {
        public int TotalFiles;
        public int ProcessedFiles;
        public int MatchedFiles;
        public string CurrentFile = string.Empty;
        public bool IsEnumeratingFiles = false;
        public double PercentComplete => TotalFiles > 0 ? (double)ProcessedFiles / TotalFiles * 100 : 0;
    }

    public class FileSearchService
    {
        private readonly HashSet<string> _supportedExtensions = new()
        {
            // Text files
            ".txt", ".log", ".csv", ".xml", ".json", ".html", ".htm", ".css", ".js", ".cs", ".cpp", ".h", ".py",
            ".java", ".php", ".rb", ".go", ".rs", ".kt", ".swift", ".ts", ".jsx", ".tsx", ".vue", ".sql",
            // Office documents
            ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", 
            // Other documents
            ".pdf", ".rtf", ".md", ".ini", ".cfg", ".config", ".yml", ".yaml", ".toml",
            // Additional text formats
            ".bat", ".ps1", ".sh", ".vbs", ".reg", ".inf"
        };

        private readonly int _maxDegreeOfParallelism = Environment.ProcessorCount;

        public async Task<List<SearchResult>> SearchFilesAsync(
            string searchPath,
            string searchTerm,
            bool caseSensitive,
            bool wholeWord,
            string fileTypeFilter,
            bool useWildcardSearch,
            IProgress<SearchProgress> progress,
            IProgress<SearchResult> resultProgress,
            CancellationToken cancellationToken)
        {
            var results = new ConcurrentBag<SearchResult>();
            var searchProgress = new SearchProgress();
            var logger = LoggingService.Instance;
            
            try
            {
                logger.LogInfo($"Starting search for '{searchTerm}' in '{searchPath}' with filter '{fileTypeFilter}'", "FileSearchService");
                
                if (!Directory.Exists(searchPath))
                {
                    logger.LogError($"Search path does not exist: {searchPath}", "FileSearchService");
                    return new List<SearchResult>();
                }

                // Phase 1: File enumeration with progress updates (async)
                searchProgress.IsEnumeratingFiles = true;
                progress?.Report(searchProgress);

                var files = await GetSupportedFilesRecursivelyAsync(searchPath, fileTypeFilter, progress, searchProgress, cancellationToken);
                
                searchProgress.IsEnumeratingFiles = false;
                searchProgress.TotalFiles = files.Count;
                progress?.Report(searchProgress);

                logger.LogInfo($"Found {files.Count} supported files to search", "FileSearchService");

                if (files.Count == 0)
                {
                    logger.LogWarning("No supported files found in the specified path", "FileSearchService");
                    return new List<SearchResult>();
                }

                // Phase 2: Search within files with real-time result updates
                var semaphore = new SemaphoreSlim(_maxDegreeOfParallelism);
                var tasks = files.Select(async file =>
                {
                    await semaphore.WaitAsync(cancellationToken);
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        
                        searchProgress.CurrentFile = IOPath.GetFileName(file);
                        progress?.Report(searchProgress);

                        var fileResults = await SearchInFileAsync(file, searchTerm, caseSensitive, wholeWord, useWildcardSearch, cancellationToken);
                        
                        // Add results in real-time
                        foreach (var result in fileResults)
                        {
                            results.Add(result);
                            resultProgress?.Report(result); // Real-time update
                        }
                        
                        if (fileResults.Any())
                        {
                            Interlocked.Increment(ref searchProgress.MatchedFiles);
                            logger.LogInfo($"Found {fileResults.Count} matches in {IOPath.GetFileName(file)}", "FileSearchService");
                        }
                        
                        Interlocked.Increment(ref searchProgress.ProcessedFiles);
                        progress?.Report(searchProgress);
                    }
                    catch (OperationCanceledException)
                    {
                        throw; // Re-throw cancellation
                    }
                    catch (Exception ex)
                    {
                        logger.LogError($"Error processing file '{IOPath.GetFileName(file)}': {ex.Message}", "FileSearchService");
                        // Continue with next file
                        Interlocked.Increment(ref searchProgress.ProcessedFiles);
                        progress?.Report(searchProgress);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                // Handle cancellation gracefully
                return results.ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during search: {ex.Message}");
            }
            
            return results.OrderBy(r => r.FilePath).ThenBy(r => r.LineNumber).ToList();
        }

        private async Task<List<string>> GetSupportedFilesRecursivelyAsync(string path, string fileTypeFilter, IProgress<SearchProgress>? progress, SearchProgress searchProgress, CancellationToken cancellationToken)
        {
            return await Task.Run(() =>
            {
                var files = new List<string>();
                var queue = new Queue<string>();
                var logger = LoggingService.Instance;
                queue.Enqueue(path);
                
                while (queue.Count > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var currentPath = queue.Dequeue();
                    
                    try
                    {
                        // Add subdirectories to queue
                        try
                        {
                            foreach (var directory in Directory.EnumerateDirectories(currentPath))
                            {
                                queue.Enqueue(directory);
                            }
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            logger.LogWarning($"Access denied to directory: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                            continue;
                        }
                        catch (DirectoryNotFoundException ex)
                        {
                            logger.LogWarning($"Directory not found: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                            continue;
                        }
                        catch (Exception ex)
                        {
                            logger.LogError($"Error accessing directory '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                            continue;
                        }
                        
                        // Add supported files from current directory
                        try
                        {
                            foreach (var file in Directory.EnumerateFiles(currentPath))
                            {
                                try
                                {
                                    if (MatchesFileFilter(file, fileTypeFilter))
                                    {
                                        files.Add(file);
                                        
                                        // Update progress during enumeration more frequently for better responsiveness
                                        if (files.Count % 50 == 0) // Update every 50 files
                                        {
                                            searchProgress.TotalFiles = files.Count;
                                            progress?.Report(searchProgress);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    logger.LogWarning($"Error checking file '{IOPath.GetFileName(file)}': {ex.Message}", "FileSearchService");
                                    continue;
                                }
                            }
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            logger.LogWarning($"Access denied to files in directory: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                            continue;
                        }
                        catch (Exception ex)
                        {
                            logger.LogError($"Error enumerating files in '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogError($"Unexpected error processing directory '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                        continue;
                    }
                }
                
                return files;
            }, cancellationToken);
        }

        private IEnumerable<string> GetSupportedFilesRecursively(string path, string fileTypeFilter, IProgress<SearchProgress>? progress, SearchProgress searchProgress, CancellationToken cancellationToken)
        {
            var files = new List<string>();
            var queue = new Queue<string>();
            var logger = LoggingService.Instance;
            queue.Enqueue(path);
            
            while (queue.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentPath = queue.Dequeue();
                
                try
                {
                    // Add subdirectories to queue
                    try
                    {
                        foreach (var directory in Directory.EnumerateDirectories(currentPath))
                        {
                            queue.Enqueue(directory);
                        }
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        logger.LogWarning($"Access denied to directory: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                        continue;
                    }
                    catch (DirectoryNotFoundException ex)
                    {
                        logger.LogWarning($"Directory not found: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                        continue;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError($"Error accessing directory '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                        continue;
                    }
                    
                    // Add supported files from current directory
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(currentPath))
                        {
                            try
                            {
                                if (MatchesFileFilter(file, fileTypeFilter))
                                {
                                    files.Add(file);
                                    
                                    // Update progress during enumeration
                                    if (files.Count % 100 == 0) // Update every 100 files to avoid excessive updates
                                    {
                                        searchProgress.TotalFiles = files.Count;
                                        progress?.Report(searchProgress);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                logger.LogWarning($"Error checking file '{IOPath.GetFileName(file)}': {ex.Message}", "FileSearchService");
                                continue;
                            }
                        }
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        logger.LogWarning($"Access denied to files in directory: {IOPath.GetFileName(currentPath)} - {ex.Message}", "FileSearchService");
                        continue;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError($"Error enumerating files in '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError($"Unexpected error processing directory '{IOPath.GetFileName(currentPath)}': {ex.Message}", "FileSearchService");
                    continue;
                }
            }
            
            return files;
        }

        private bool MatchesFileFilter(string filePath, string fileTypeFilter)
        {
            if (string.IsNullOrEmpty(fileTypeFilter) || fileTypeFilter == "*.*")
            {
                // Default: check against supported extensions
                var extension = IOPath.GetExtension(filePath).ToLowerInvariant();
                return _supportedExtensions.Contains(extension);
            }

            var fileName = IOPath.GetFileName(filePath).ToLowerInvariant();
            var filters = fileTypeFilter.Split(';', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var filter in filters)
            {
                var trimmedFilter = filter.Trim().ToLowerInvariant();
                
                if (trimmedFilter == "*.*")
                {
                    var extension = IOPath.GetExtension(filePath).ToLowerInvariant();
                    if (_supportedExtensions.Contains(extension))
                        return true;
                }
                else if (trimmedFilter.StartsWith("*."))
                {
                    var filterExtension = trimmedFilter.Substring(1); // Remove the *
                    if (fileName.EndsWith(filterExtension))
                        return true;
                }
                else if (trimmedFilter.Contains('*') || trimmedFilter.Contains('?'))
                {
                    // Basic wildcard matching
                    if (MatchesWildcardPattern(fileName, trimmedFilter, false))
                        return true;
                }
                else
                {
                    // Exact match
                    if (fileName == trimmedFilter)
                        return true;
                }
            }
            
            return false;
        }

        private bool MatchesWildcardPattern(string input, string pattern, bool caseSensitive = false)
        {
            // Convert wildcard pattern to regex
            // For content search, we want to find the pattern anywhere in the line, not just match the entire line
            var regexPattern = System.Text.RegularExpressions.Regex.Escape(pattern)
                .Replace("\\*", ".*")
                .Replace("\\?", ".");
            
            var options = caseSensitive ? System.Text.RegularExpressions.RegexOptions.None : System.Text.RegularExpressions.RegexOptions.IgnoreCase;
            return System.Text.RegularExpressions.Regex.IsMatch(input, regexPattern, options);
        }

        private async Task<List<SearchResult>> SearchInFileAsync(
            string filePath, 
            string searchTerm, 
            bool caseSensitive, 
            bool wholeWord,
            bool useWildcardSearch,
            CancellationToken cancellationToken)
        {
            var results = new List<SearchResult>();
            var logger = LoggingService.Instance;
            
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                var content = await ExtractTextFromFileAsync(filePath, cancellationToken);
                if (string.IsNullOrEmpty(content))
                {
                    return results;
                }

                var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
                var lines = content.Split('\n');
                
                for (int i = 0; i < lines.Length; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    
                    var line = lines[i];
                    bool containsTerm;
                    
                    if (useWildcardSearch)
                    {
                        containsTerm = MatchesWildcardPattern(line, searchTerm, caseSensitive);
                    }
                    else if (wholeWord)
                    {
                        containsTerm = IsWholeWordMatch(line, searchTerm, comparison);
                    }
                    else
                    {
                        containsTerm = line.Contains(searchTerm, comparison);
                    }
                    
                    if (containsTerm)
                    {
                        var contextLines = GetContextLines(lines, i, 5);
                        var fileInfo = new FileInfo(filePath);
                        results.Add(new SearchResult
                        {
                            FilePath = filePath,
                            FileName = Path.GetFileName(filePath),
                            FileExtension = Path.GetExtension(filePath),
                            FileSize = fileInfo.Exists ? fileInfo.Length : 0,
                            LastModified = fileInfo.Exists ? fileInfo.LastWriteTime : DateTime.MinValue,
                            LineNumber = i + 1,
                            Line = line.Trim(),
                            MatchingLine = line.Trim(),
                            ContextLines = contextLines
                        });
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning($"Access denied to file: {IOPath.GetFileName(filePath)} - {ex.Message}", "FileSearchService");
            }
            catch (FileNotFoundException ex)
            {
                logger.LogWarning($"File not found: {IOPath.GetFileName(filePath)} - {ex.Message}", "FileSearchService");
            }
            catch (IOException ex)
            {
                logger.LogWarning($"I/O error reading file: {IOPath.GetFileName(filePath)} - {ex.Message}", "FileSearchService");
            }
            catch (Exception ex)
            {
                logger.LogError($"Error searching file '{IOPath.GetFileName(filePath)}': {ex.Message}", "FileSearchService");
            }
            
            return results;
        }

        private async Task<string> ExtractTextFromFileAsync(string filePath, CancellationToken cancellationToken)
        {
            return await Task.Run(() => ExtractTextFromFile(filePath), cancellationToken);
        }

        private string ExtractTextFromFile(string filePath)
        {
            var extension = IOPath.GetExtension(filePath).ToLowerInvariant();

            return extension switch
            {
                ".txt" or ".log" or ".csv" or ".xml" or ".json" or ".html" or ".htm" or ".css" or ".js" or ".cs" 
                or ".cpp" or ".h" or ".py" or ".java" or ".php" or ".rb" or ".go" or ".rs" or ".kt" or ".swift" 
                or ".ts" or ".jsx" or ".tsx" or ".vue" or ".sql" or ".md" or ".ini" or ".cfg" or ".config" 
                or ".yml" or ".yaml" or ".toml" or ".bat" or ".ps1" or ".sh" or ".vbs" or ".reg" or ".inf" or ".rtf" 
                    => ExtractTextFromPlainFile(filePath),
                ".doc" or ".docx" => ExtractTextFromWord(filePath),
                ".xls" or ".xlsx" => ExtractTextFromExcel(filePath),
                ".ppt" or ".pptx" => ExtractTextFromPowerPoint(filePath),
                ".pdf" => ExtractTextFromPdf(filePath),
                _ => string.Empty
            };
        }

        private string ExtractTextFromPlainFile(string filePath)
        {
            try
            {
                // Try different encodings for better compatibility
                var encodings = new[] { Encoding.UTF8, Encoding.Default, Encoding.ASCII, Encoding.Unicode };
                
                foreach (var encoding in encodings)
                {
                    try
                    {
                        return File.ReadAllText(filePath, encoding);
                    }
                    catch (DecoderFallbackException)
                    {
                        continue;
                    }
                }
                
                return string.Empty;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading plain file {filePath}: {ex.Message}");
                return string.Empty;
            }
        }

        private string ExtractTextFromWord(string filePath)
        {
            var text = new StringBuilder();
            var extension = IOPath.GetExtension(filePath).ToLowerInvariant();
            
            try
            {
                if (extension == ".docx")
                {
                    // Handle .docx files with OpenXML
                    using var document = WordprocessingDocument.Open(filePath, false);
                    if (document.MainDocumentPart != null)
                    {
                        // Extract text from headers
                        foreach (var headerPart in document.MainDocumentPart.HeaderParts)
                        {
                            if (headerPart.Header != null)
                            {
                                var headerParagraphs = headerPart.Header.Elements<Paragraph>();
                                foreach (var paragraph in headerParagraphs)
                                {
                                    text.AppendLine(paragraph.InnerText);
                                }
                                
                                var headerTables = headerPart.Header.Elements<Table>();
                                foreach (var table in headerTables)
                                {
                                    foreach (var row in table.Elements<TableRow>())
                                    {
                                        foreach (var cell in row.Elements<TableCell>())
                                        {
                                            text.Append(cell.InnerText + " ");
                                        }
                                        text.AppendLine();
                                    }
                                }
                            }
                        }
                        
                        // Extract text from main document body
                        if (document.MainDocumentPart.Document.Body != null)
                        {
                            // Extract text from paragraphs
                            var paragraphs = document.MainDocumentPart.Document.Body.Elements<Paragraph>();
                            foreach (var paragraph in paragraphs)
                            {
                                text.AppendLine(paragraph.InnerText);
                            }
                            
                            // Extract text from tables
                            var tables = document.MainDocumentPart.Document.Body.Elements<Table>();
                            foreach (var table in tables)
                            {
                                foreach (var row in table.Elements<TableRow>())
                                {
                                    foreach (var cell in row.Elements<TableCell>())
                                    {
                                        text.Append(cell.InnerText + " ");
                                    }
                                    text.AppendLine();
                                }
                            }
                        }
                        
                        // Extract text from footers
                        foreach (var footerPart in document.MainDocumentPart.FooterParts)
                        {
                            if (footerPart.Footer != null)
                            {
                                var footerParagraphs = footerPart.Footer.Elements<Paragraph>();
                                foreach (var paragraph in footerParagraphs)
                                {
                                    text.AppendLine(paragraph.InnerText);
                                }
                                
                                var footerTables = footerPart.Footer.Elements<Table>();
                                foreach (var table in footerTables)
                                {
                                    foreach (var row in table.Elements<TableRow>())
                                    {
                                        foreach (var cell in row.Elements<TableCell>())
                                        {
                                            text.Append(cell.InnerText + " ");
                                        }
                                        text.AppendLine();
                                    }
                                }
                            }
                        }
                    }
                }
                else
                {
                    // For .doc files, try to read as plain text (basic fallback)
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
            }
            catch
            {
                // Log the specific error and fallback
                try
                {
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
                catch
                {
                    return string.Empty;
                }
            }
            
            return text.ToString();
        }

        private string ExtractTextFromExcel(string filePath)
        {
            var text = new StringBuilder();
            var extension = IOPath.GetExtension(filePath).ToLowerInvariant();
            
            try
            {
                if (extension == ".xlsx")
                {
                    // Handle .xlsx files with EPPlus
                    ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                    using var package = new ExcelPackage(new FileInfo(filePath));
                    
                    foreach (var worksheet in package.Workbook.Worksheets)
                    {
                        text.AppendLine($"Sheet: {worksheet.Name}");
                        
                        var start = worksheet.Dimension?.Start;
                        var end = worksheet.Dimension?.End;
                        
                        if (start != null && end != null)
                        {
                            for (int row = start.Row; row <= end.Row; row++)
                            {
                                for (int col = start.Column; col <= end.Column; col++)
                                {
                                    var cellValue = worksheet.Cells[row, col].Value?.ToString();
                                    if (!string.IsNullOrWhiteSpace(cellValue))
                                    {
                                        text.Append(cellValue + " ");
                                    }
                                }
                                text.AppendLine();
                            }
                        }
                    }
                }
                else
                {
                    // For .xls files, try to read as plain text (basic fallback)
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
            }
            catch
            {
                // Fallback for any Excel file
                try
                {
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
                catch
                {
                    return string.Empty;
                }
            }
            
            return text.ToString();
        }

        private string ExtractTextFromPowerPoint(string filePath)
        {
            var text = new StringBuilder();
            var extension = IOPath.GetExtension(filePath).ToLowerInvariant();
            
            try
            {
                if (extension == ".pptx")
                {
                    // Handle .pptx files with OpenXML
                    using var presentationDocument = PresentationDocument.Open(filePath, false);
                    
                    if (presentationDocument.PresentationPart?.Presentation.SlideIdList != null)
                    {
                        foreach (var slideId in presentationDocument.PresentationPart.Presentation.SlideIdList.Elements<DocumentFormat.OpenXml.Presentation.SlideId>())
                        {
                            var slidePart = (SlidePart)presentationDocument.PresentationPart.GetPartById(slideId.RelationshipId!);
                            
                            if (slidePart.Slide != null)
                            {
                                text.AppendLine($"Slide:");
                                
                                // Extract text from slide
                                var textElements = slidePart.Slide.Descendants<DocumentFormat.OpenXml.Drawing.Text>();
                                foreach (var textElement in textElements)
                                {
                                    if (!string.IsNullOrWhiteSpace(textElement.Text))
                                    {
                                        text.AppendLine(textElement.Text);
                                    }
                                }
                            }
                        }
                    }
                }
                else
                {
                    // For .ppt files, try to read as plain text (basic fallback)
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
            }
            catch
            {
                // Fallback for any PowerPoint file
                try
                {
                    return File.ReadAllText(filePath, Encoding.UTF8);
                }
                catch
                {
                    return string.Empty;
                }
            }
            
            return text.ToString();
        }

        private string ExtractTextFromPdf(string filePath)
        {
            try
            {
                using var pdfReader = new PdfReader(filePath);
                using var pdfDocument = new PdfDocument(pdfReader);
                
                var text = new StringBuilder();
                
                for (int page = 1; page <= pdfDocument.GetNumberOfPages(); page++)
                {
                    var pdfPage = pdfDocument.GetPage(page);
                    var strategy = new SimpleTextExtractionStrategy();
                    var pageText = PdfTextExtractor.GetTextFromPage(pdfPage, strategy);
                    text.AppendLine(pageText);
                }
                
                return text.ToString();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error extracting text from PDF {filePath}: {ex.Message}");
                return string.Empty;
            }
        }

        private bool IsWholeWordMatch(string line, string searchTerm, StringComparison comparison)
        {
            var index = 0;
            while ((index = line.IndexOf(searchTerm, index, comparison)) != -1)
            {
                var isWordStart = index == 0 || !char.IsLetterOrDigit(line[index - 1]);
                var isWordEnd = index + searchTerm.Length == line.Length || 
                                !char.IsLetterOrDigit(line[index + searchTerm.Length]);
                
                if (isWordStart && isWordEnd)
                {
                    return true;
                }
                
                index++;
            }
            
            return false;
        }

        private List<string> GetContextLines(string[] lines, int targetLineIndex, int contextSize)
        {
            var contextLines = new List<string>();
            var start = Math.Max(0, targetLineIndex - contextSize);
            var end = Math.Min(lines.Length - 1, targetLineIndex + contextSize);
            
            for (int i = start; i <= end; i++)
            {
                var prefix = i == targetLineIndex ? ">>> " : "    ";
                contextLines.Add($"{prefix}{i + 1}: {lines[i].Trim()}");
            }
            
            return contextLines;
        }

        // Legacy method for backward compatibility
        public List<SearchResult> SearchInDirectory(string searchPath, string searchTerm, string[] extensions)
        {
            var results = new List<SearchResult>();
            
            try
            {
                if (!Directory.Exists(searchPath))
                {
                    return results;
                }

                var files = Directory.EnumerateFiles(searchPath, "*", SearchOption.AllDirectories)
                    .Where(file => extensions.Contains(IOPath.GetExtension(file).ToLowerInvariant()));

                foreach (var file in files)
                {
                    try
                    {
                        var content = ExtractTextFromFile(file);
                        if (string.IsNullOrEmpty(content))
                        {
                            continue;
                        }

                        var lines = content.Split('\n');
                        for (int i = 0; i < lines.Length; i++)
                        {
                            var line = lines[i];
                            if (line.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                            {
                                var contextLines = GetContextLines(lines, i, 5);
                                results.Add(new SearchResult
                                {
                                    FilePath = file,
                                    LineNumber = i + 1,
                                    Line = line.Trim(),
                                    ContextLines = contextLines
                                });
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error searching file {file}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during directory search: {ex.Message}");
            }
            
            return results.OrderBy(r => r.FilePath).ThenBy(r => r.LineNumber).ToList();
        }
    }
}
