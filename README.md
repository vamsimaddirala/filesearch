# File Search Application

A modern Windows desktop application for searching text within files across multiple formats including TXT, DOC, DOCX, XLS, XLSX, PDF, and more.

## Features

- **Modern Material Design UI** - Clean, intuitive interface with Material Design elements
- **Multiple File Format Support** - Search in text files, Word documents, Excel spreadsheets, PDFs, and more
- **Recursive Directory Search** - Search through all subdirectories automatically
- **Advanced Search Options** - Case-sensitive search and whole word matching
- **Real-time Progress** - Live status updates during search operations
- **Interactive Results** - Click to open files or navigate to their locations
- **Cancellable Operations** - Stop long-running searches at any time

## Supported File Types

- **Text Files**: .txt, .log, .csv, .xml, .json, .html, .css, .js, .cs, .cpp, .py, .md
- **Microsoft Office**: .doc, .docx, .xls, .xlsx
- **Adobe PDF**: .pdf
- **Configuration Files**: .ini, .cfg, .config

## System Requirements

- Windows 10 or later
- .NET 8.0 Runtime
- Minimum 4GB RAM recommended
- 100MB free disk space

## Building the Application

1. Install .NET 8.0 SDK
2. Open the project in Visual Studio or VS Code
3. Restore NuGet packages: `dotnet restore`
4. Build the solution: `dotnet build`
5. Run the application: `dotnet run`

## Usage

1. **Select Search Folder**: Click "BROWSE" to select the root directory for your search
2. **Enter Search Term**: Type the text you want to find in the search box
3. **Configure Options**: 
   - Enable "Case Sensitive" for exact case matching
   - Enable "Whole Word" to match complete words only
4. **Start Search**: Click "SEARCH" to begin the operation
5. **View Results**: Results appear in the table below with file details
6. **Open Files**: Use the action buttons to open files or navigate to their folders

## Architecture

The application follows the MVVM (Model-View-ViewModel) pattern:

- **Models**: `SearchResult` - Represents a single search match
- **Services**: `FileSearchService` - Handles file searching and text extraction
- **ViewModels**: `MainViewModel` - Manages UI state and commands
- **Views**: `MainWindow` - The main user interface

## Dependencies

- **MaterialDesignThemes** - Modern UI components
- **DocumentFormat.OpenXml** - Office document processing
- **EPPlus** - Excel file handling
- **iTextSharp** - PDF text extraction

## License

This project is licensed under the MIT License.
