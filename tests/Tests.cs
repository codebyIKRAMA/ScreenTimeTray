using System;
using System.Collections.Generic;
using System.IO;
using ScreenTimeTray;

static class Tests
{
    static int failed, passed;

    static void Eq(object expected, object actual, string name)
    {
        if (object.Equals(expected, actual)) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL " + name + ": expected <" + expected + "> got <" + actual + ">");
    }

    static int Main()
    {
        DateTime thu = new DateTime(2026, 12, 3);
        Eq(new DateTime(2026, 11, 29), Rules.WeekStart(thu), "week start from Thursday");
        Eq(new DateTime(2026, 11, 29), Rules.WeekStart(new DateTime(2026, 11, 29)), "week start on Sunday");
        Eq(new DateTime(2026, 11, 29), Rules.WeekStart(new DateTime(2026, 12, 5, 23, 59, 0)), "week start on Saturday night");

        Eq("youtube.com", Rules.SiteFromAddress("https://www.youtube.com/watch?v=1"), "full url");
        Eq("github.com", Rules.SiteFromAddress("github.com/a"), "scheme-less url");
        Eq("mail.google.com", Rules.SiteFromAddress("mail.google.com/mail/u/0/#inbox"), "subdomain");
        Eq("localhost", Rules.SiteFromAddress("localhost:3000/x"), "localhost");
        Eq("", Rules.SiteFromAddress("how to cook"), "search words");
        Eq("", Rules.SiteFromAddress("password123"), "single word");
        Eq("", Rules.SiteFromAddress("chrome://settings"), "browser page");
        Eq("", Rules.SiteFromAddress("edge://newtab"), "edge page");
        Eq("", Rules.SiteFromAddress("file:///C:/a.pdf"), "local file");
        Eq("", Rules.SiteFromAddress("someone@example.com"), "email text");
        Eq("", Rules.SiteFromAddress(""), "empty");
        Eq("", Rules.SiteFromAddress(null), "null");

        Eq("5h 12m", Rules.Duration(5 * 3600 + 12 * 60 + 59), "hours");
        Eq("38m", Rules.Duration(38 * 60), "minutes");
        Eq("<1m", Rules.Duration(59), "under a minute");

        Eq(true, Rules.ShouldCount(10, false, false), "active");
        Eq(false, Rules.ShouldCount(301, false, false), "idle");
        Eq(true, Rules.ShouldCount(301, true, false), "idle with sound");
        Eq(false, Rules.ShouldCount(1, true, true), "locked");

        Eq(true, Rules.IsPrivateProfile("Incognito"), "chrome incognito");
        Eq(true, Rules.IsPrivateProfile("InPrivate browsing"), "edge inprivate");
        Eq(false, Rules.IsPrivateProfile("Profile 1 Profile, Please sign in"), "edge normal");
        Eq(true, Rules.IsPrivateProfile(null), "unknown is treated as private");

        Eq(false, Rules.IsPrivateWindow("Address and search bar", "Profile 1"), "English normal window");
        Eq(true, Rules.IsPrivateWindow("Address and search bar", "Incognito"), "English private window");
        Eq(true, Rules.IsPrivateWindow("Adress- und Suchleiste", "Inkognito"), "other language private window");
        Eq(true, Rules.IsPrivateWindow("Adress- und Suchleiste", "Profil 1"), "other language: private words unknown");
        Eq(true, Rules.IsPrivateWindow(null, "Profile 1"), "unnamed address bar");

        Eq(1.02, Rules.CapSample(1.02), "normal sample");
        Eq(5.0, Rules.CapSample(28800), "sleep gap not counted");
        Eq(0.0, Rules.CapSample(-3), "negative sample");

        string path = Path.Combine(Path.GetTempPath(), "stt-test-" + Guid.NewGuid().ToString("N") + ".tsv");
        Store s = new Store(path);
        s.Add(thu, "Chrome", "youtube.com", 100);
        s.Add(thu, "Chrome", "github.com", 40);
        s.Add(thu, "Chrome", "", 10);
        s.Add(thu, "Code", "", 120);
        s.Add(thu, "A", "", 5);
        s.Add(thu, "B", "", 4);
        s.Add(thu, "C", "", 3);
        s.Add(thu, "D", "", 2);
        s.Add(thu.AddDays(-1), "Code", "", 1000);
        s.Add(thu.AddDays(-5), "Old", "", 9000);

        List<Usage> top = s.Top(thu, thu, 5);
        Eq(5, top.Count, "top limit");
        Eq("Chrome", top[0].Name, "top first");
        Eq(150.0, top[0].Seconds, "sites add into app total");
        Eq("Code", top[1].Name, "today excludes yesterday");
        Eq(284.0, s.Total(thu, thu), "today total");
        Eq("Code", s.Top(Rules.WeekStart(thu), thu, 5)[0].Name, "week includes yesterday");
        Eq(1284.0, s.Total(Rules.WeekStart(thu), thu), "week excludes last week");

        double[] days = s.DayTotals(Rules.WeekStart(thu));
        Eq(7, days.Length, "seven days");
        Eq(1000.0, days[3], "Wednesday total");
        Eq(284.0, days[4], "Thursday total");
        Eq(0.0, days[5], "Friday empty");
        Eq(9000.0, s.DayTotals(Rules.WeekStart(thu).AddDays(-7))[6], "last week Saturday");

        List<Usage> sites = s.TopSites("Chrome", thu, thu, 5);
        Eq(2, sites.Count, "unnamed time is not a site");
        Eq("youtube.com", sites[0].Name, "top site");

        s.Save();
        s.Save();
        Eq(284.0, new Store(path).Total(thu, thu), "round trip after saving twice");

        File.AppendAllText(path, "garbage\r\n2026-12-03\tX\t\tnotanumber\r\n2026-12-03\tX\r\n2026-12-03\tX\t\tNaN\r\n2026-12");
        Eq(284.0, new Store(path).Total(thu, thu), "bad lines skipped");

        s.Add(thu.AddDays(-59), "Keep", "", 1);
        s.Add(thu.AddDays(-60), "Drop", "", 1);
        s.Prune(thu);
        Eq(1.0, s.Total(thu.AddDays(-59), thu.AddDays(-59)), "keeps 60th day");
        Eq(0.0, s.Total(thu.AddDays(-60), thu.AddDays(-60)), "drops 61st day");

        s.Add(thu, "Tab\tName\r\n", "", 7);
        s.Save();
        Eq(291.0, new Store(path).Total(thu, thu), "tabs in names do not break the file");
        File.Delete(path);

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
