using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FileSearchApp.ViewModels;

namespace FileSearchApp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            SetWindowIcon();
        }

        private void SetWindowIcon()
        {
            // Create a simple search icon using DrawingImage
            var drawing = new DrawingGroup();
            
            // Draw magnifying glass circle
            var circleGeometry = new EllipseGeometry(new Point(12, 12), 8, 8);
            var circlePen = new Pen(Brushes.DodgerBlue, 2);
            drawing.Children.Add(new GeometryDrawing(null, circlePen, circleGeometry));
            
            // Draw magnifying glass handle
            var handleGeometry = new LineGeometry(new Point(18, 18), new Point(24, 24));
            var handlePen = new Pen(Brushes.DodgerBlue, 2);
            drawing.Children.Add(new GeometryDrawing(null, handlePen, handleGeometry));
            
            // Draw a small document/file symbol inside
            var docGeometry = new RectangleGeometry(new Rect(8, 8, 6, 8));
            drawing.Children.Add(new GeometryDrawing(Brushes.LightBlue, null, docGeometry));
            
            var drawingImage = new DrawingImage(drawing);
            drawingImage.Freeze();
            
            this.Icon = drawingImage;
        }
    }
}
