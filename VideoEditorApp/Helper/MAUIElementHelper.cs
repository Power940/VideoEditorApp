namespace VideoEditorApp.Helper
{
    public static class MAUIElementHelper
    {
        public static Rect GetBoundsRelativeToPage(VisualElement element)
        {
            double x = element.X;
            double y = element.Y;

            Element? parent = element.Parent;
            while (parent is VisualElement parentView && parentView is not MainPage)
            {
                x += parentView.X;
                y += parentView.Y;
                parent = parentView.Parent;
            }

            return new Rect(x, y, element.Width, element.Height);
        }
    }
}
