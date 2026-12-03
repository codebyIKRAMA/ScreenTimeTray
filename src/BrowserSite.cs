using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace ScreenTimeTray
{
    // Reads the site of the active tab from a Chrome or Edge address bar.
    class BrowserSite
    {
        private class Window
        {
            public AutomationElement Bar;
            public bool Private;
            public string Last = "";
            public DateTime NextSearch;
        }

        private readonly Dictionary<IntPtr, Window> windows = new Dictionary<IntPtr, Window>();

        // Host name, or "" for private windows, browser pages and anything unreadable.
        public string Get(IntPtr handle)
        {
            Window window;
            if (!windows.TryGetValue(handle, out window))
            {
                if (windows.Count > 100) windows.Clear();
                windows[handle] = window = new Window();
            }

            try
            {
                if (window.Bar == null && !Find(handle, window)) return window.Last; // full screen
                if (window.Private) return "";

                string text = ((ValuePattern)window.Bar.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                if (text.Length == 0) window.Last = "";
                else if (!window.Bar.Current.HasKeyboardFocus) window.Last = Rules.SiteFromAddress(text);
                return window.Last; // while typing, stay on the previous site
            }
            catch (ElementNotAvailableException) { window.Bar = null; }
            catch (InvalidOperationException) { window.Bar = null; }
            catch (COMException) { window.Bar = null; }
            return window.Private ? "" : window.Last;
        }

        private static bool Find(IntPtr handle, Window window)
        {
            // Searching walks the whole page when there is no address bar, so do it rarely.
            if (DateTime.UtcNow < window.NextSearch) return false;
            window.NextSearch = DateTime.UtcNow.AddSeconds(5);

            AutomationElement root = AutomationElement.FromHandle(handle);
            AutomationElement bar = root.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ClassNameProperty, "OmniboxViewViews"));
            if (bar == null) return false;

            AutomationElement profile = root.FindFirst(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.ClassNameProperty, "AvatarToolbarButton"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "EdgeAvatarToolbarButton")));
            window.Private = Rules.IsPrivateWindow(bar.Current.Name, profile == null ? null : profile.Current.Name);
            window.Bar = bar;
            window.NextSearch = DateTime.MinValue;
            return true;
        }
    }
}
