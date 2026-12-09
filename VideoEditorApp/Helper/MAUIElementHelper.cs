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

        public static TimeSpan? TimeType_ENT_Unfocused(Entry view, TimeSpan original)
        {
            if (TimeSpan.TryParseExact(view.Text, @"hh\:mm\:ss\.fff", null, out TimeSpan value))
            {
                return value;
            }
            else
            {
                if (view.Text.Count(':') == 2 && view.Text.Count('.') == 1 && view.Text.Length <= 12)
                {
                    string[] sections = view.Text.Split([':', '.']);
                    view.Text = "";

                    if (sections.Length != 4) { view.Text = original.ToString(@"hh\:mm\:ss\.fff"); }

                    for (int i = 0; i < sections.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(sections[i]))
                        {
                            view.Text += sections[i].PadLeft(i == 3 ? 3 : 2, '0');
                        }
                        else
                        {
                            view.Text += i == 3 ? "000" : "00";
                        }

                        view.Text += i == 0 || i == 1 ? ":" : i == 2 ? "." : "";
                    }
                }

                if (TimeSpan.TryParseExact(view.Text, @"hh\:mm\:ss\.fff", null, out value))
                {
                    return value;
                }
                else
                {
                    view.Text = original.ToString(@"hh\:mm\:ss\.fff");
                }
            }

            return null;
        }
    }
}
