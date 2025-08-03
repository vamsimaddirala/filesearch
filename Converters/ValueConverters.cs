using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;

namespace FileSearchApp
{
    public class BooleanAndConverter : IMultiValueConverter
    {
        public static readonly BooleanAndConverter Instance = new();

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            return values.OfType<bool>().All(b => b);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class InverseBooleanConverter : IValueConverter
    {
        public static readonly InverseBooleanConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool boolValue ? !boolValue : false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool boolValue ? !boolValue : false;
        }
    }

    public class ZeroToVisibilityConverter : IValueConverter
    {
        public static readonly ZeroToVisibilityConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int intValue)
            {
                return intValue == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StringToVisibilityConverter : IValueConverter
    {
        public static readonly StringToVisibilityConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isEmpty = string.IsNullOrEmpty(value as string);
            bool invert = parameter?.ToString()?.ToLower() == "invert";
            
            if (invert)
                return isEmpty ? Visibility.Collapsed : Visibility.Visible;
            else
                return isEmpty ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class NullToVisibilityConverter : IValueConverter
    {
        public static readonly NullToVisibilityConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isInverse = parameter?.ToString() == "Inverse";
            bool isNull = value == null;
            
            if (isInverse)
                return isNull ? Visibility.Visible : Visibility.Collapsed;
            else
                return isNull ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BooleanToTextConverter : IValueConverter
    {
        public static readonly BooleanToTextConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue && parameter is string param)
            {
                var options = param.Split('|');
                if (options.Length == 2)
                {
                    return boolValue ? options[0] : options[1];
                }
            }
            return value?.ToString() ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class FileTypeToIconConverter : IValueConverter
    {
        public static readonly FileTypeToIconConverter Instance = new();
        
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string extension)
            {
                string normalizedExt = extension.ToLower().TrimStart('.');
                
                string iconFileName = normalizedExt switch
                {
                    // Microsoft Office
                    "doc" or "docx" => "docx.svg",
                    "docm" => "docm.svg",
                    "xls" or "xlsx" => "xlsx.svg", 
                    "xlsm" => "xlsm.svg",
                    "ppt" or "pptx" => "pptx.svg",
                    "pptm" => "pptm.svg",
                    
                    // Adobe
                    "pdf" => "pdf.svg",
                    "psd" => "psd.svg",
                    "ai" => "ai.svg",
                    
                    // Text files
                    "txt" => "txt.svg",
                    "log" => "log.svg",
                    "md" => "md.svg",
                    
                    // Code files
                    "cs" => "cs.svg",
                    "js" => "js.svg",
                    "ts" => "ts.svg",
                    "jsx" => "jsx.svg",
                    "py" => "py.svg",
                    "java" => "java.svg",
                    "cpp" => "cpp.svg",
                    "c" => "c.svg",
                    "h" => "h.svg",
                    "php" => "php.svg",
                    "rb" => "rb.svg",
                    "go" => "go.svg",
                    "swift" => "swift.svg",
                    "kt" => "kt.svg",
                    "dart" => "dart.svg",
                    
                    // Web files
                    "html" or "htm" => "html.svg",
                    "css" => "css.svg",
                    "scss" => "scss.svg",
                    "sass" => "sass.svg",
                    "xml" => "xml.svg",
                    "json" => "json.svg",
                    "yaml" or "yml" => "yaml.svg",
                    "xaml" => "xaml.svg",
                    
                    // Project files
                    "csproj" => "csproj.svg",
                    "sln" => "sln.svg",
                    
                    // Media files - Images
                    "jpg" or "jpeg" => "jpg.svg",
                    "png" => "png.svg",
                    "gif" => "gif.svg",
                    "bmp" => "bmp.svg",
                    "svg" => "svg.svg",
                    "ico" => "ico.svg",
                    
                    // Media files - Audio
                    "mp3" => "mp3.svg",
                    "wav" => "wav.svg",
                    "flac" => "flac.svg",
                    "aac" => "aac.svg",
                    
                    // Media files - Video
                    "mp4" => "mp4.svg",
                    "avi" => "avi.svg",
                    "mov" => "mov.svg",
                    "mkv" => "mkv.svg",
                    
                    // Archive files
                    "zip" => "zip.svg",
                    "rar" => "rar.svg",
                    "7z" => "7z.svg",
                    "gz" => "gz.svg",
                    
                    // Database
                    "sql" => "sql.svg",
                    "db" => "db.svg",
                    
                    // Configuration
                    "config" => "config.svg",
                    "ini" => "ini.svg",
                    "conf" => "conf.svg",
                    
                    // Executables
                    "exe" => "exe.svg",
                    "dll" => "dll.svg",
                    "bat" => "bat.svg",
                    "cmd" => "cmd.svg",
                    "ps1" => "ps1.svg",
                    
                    // Default - try direct mapping
                    _ => $"{normalizedExt}.svg"
                };

                // Try to load SVG using SharpVectors
                try
                {
                    var baseDirectory = System.AppDomain.CurrentDomain.BaseDirectory;
                    var iconPath = System.IO.Path.Combine(baseDirectory, "fileIcons", iconFileName);
                    
                    if (System.IO.File.Exists(iconPath))
                    {
                        // Use SharpVectors to render SVG
                        var settings = new WpfDrawingSettings();
                        var converter = new FileSvgReader(settings);
                        var drawingGroup = converter.Read(iconPath);
                        
                        if (drawingGroup != null)
                        {
                            var image = new System.Windows.Media.DrawingImage(drawingGroup);
                            return image;
                        }
                    }
                    else
                    {
                        // Try default.svg
                        var defaultPath = System.IO.Path.Combine(baseDirectory, "fileIcons", "default.svg");
                        if (System.IO.File.Exists(defaultPath))
                        {
                            var settings = new WpfDrawingSettings();
                            var converter = new FileSvgReader(settings);
                            var drawingGroup = converter.Read(defaultPath);
                            
                            if (drawingGroup != null)
                            {
                                var image = new System.Windows.Media.DrawingImage(drawingGroup);
                                return image;
                            }
                        }
                    }
                }
                catch
                {
                    // Fall back to emoji/text icons
                }
                
                // Fallback to emoji icons if SVG fails
                return GetEmojiIcon(normalizedExt);
            }
            
            return "📄"; // Default file icon
        }
        
        private static string GetEmojiIcon(string normalizedExt)
        {
            return normalizedExt switch
            {
                // Microsoft Office - use recognizable symbols
                "doc" or "docx" => "📄",
                "docm" => "📄",
                "xls" or "xlsx" => "📊", 
                "xlsm" => "📊",
                "ppt" or "pptx" => "📽️",
                "pptm" => "📽️",
                
                // Adobe
                "pdf" => "📕",
                "psd" => "🎨",
                "ai" => "🎨",
                
                // Text files
                "txt" => "📝",
                "log" => "📋",
                "md" => "📓",
                
                // Code files - use programming symbols
                "cs" => "C#",
                "js" => "JS",
                "ts" => "TS",
                "jsx" => "⚛️",
                "py" => "🐍",
                "java" => "☕",
                "cpp" => "C++",
                "c" => "C",
                "h" => "H",
                "php" => "🐘",
                "rb" => "💎",
                "go" => "🐹",
                "swift" => "🦉",
                "kt" => "🅺",
                "dart" => "🎯",
                
                // Web files
                "html" or "htm" => "🌐",
                "css" => "🎨",
                "scss" or "sass" => "🎨",
                "xml" => "📰",
                "json" => "📋",
                "yaml" or "yml" => "📋",
                "xaml" => "🖼️",
                
                // Project files
                "csproj" => "🔧",
                "sln" => "📁",
                
                // Media files - Images
                "jpg" or "jpeg" => "🖼️",
                "png" => "�️",
                "gif" => "🎞️",
                "bmp" => "🖼️",
                "svg" => "🎨",
                "ico" => "🏷️",
                
                // Media files - Audio
                "mp3" => "🎵",
                "wav" => "🎵",
                "flac" => "🎵",
                "aac" => "🎵",
                
                // Media files - Video
                "mp4" => "🎬",
                "avi" => "🎬",
                "mov" => "🎬",
                "mkv" => "🎬",
                
                // Archive files
                "zip" => "📦",
                "rar" => "📦",
                "7z" => "📦",
                "gz" => "📦",
                
                // Database
                "sql" => "🗃️",
                "db" => "🗃️",
                
                // Configuration
                "config" => "⚙️",
                "ini" => "⚙️",
                "conf" => "⚙️",
                
                // Executables
                "exe" => "⚡",
                "dll" => "🔧",
                "bat" => "⚡",
                "cmd" => "⚡",
                "ps1" => "💻",
                
                // Default - show clean extension
                _ => normalizedExt.Length <= 4 ? normalizedExt.ToUpper() : "📄"
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
