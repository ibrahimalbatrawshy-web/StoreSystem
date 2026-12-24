using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StoreManagement.Desktop.Services;

internal static class Brand
{
    public static Image Logo(double width)
    {
        var image = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/StoreManagement.Desktop;component/Brand/Dokkanji.png")),
            Width = width, Height = width * 238 / 620,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Thickness(0, 0, 0, 6)
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(image, "دكّانجي | Dokkanji");
        return image;
    }
}
