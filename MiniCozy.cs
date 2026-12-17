// Mini Cozy Room Auto Collector / 미니 코지 룸 자동 수령 (트레이 앱)
// - 택배: 게이지가 초록이면 우클릭 → 나온 상자 좌클릭
// - 턴테이블: 주기마다 연속 클릭해서 쌓인 음표 받음 (음표 숫자가 바뀌는지로 판단)
// - 받을 게 있을 때만, PC 입력이 일정 시간 없을 때 잠깐 창을 꺼내서 처리하고 되돌림
// 빌드: build.bat (윈도우 기본 C# 컴파일러 사용, 설치 불필요)
// C# 5 문법만 사용 (윈도우 기본 csc 컴파일러 호환)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class W
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    public static uint IdleMs()
    {
        LASTINPUTINFO i = new LASTINPUTINFO();
        i.cbSize = (uint)Marshal.SizeOf(i);
        GetLastInputInfo(ref i);
        return unchecked((uint)Environment.TickCount - i.dwTime);
    }

    public static Point Cursor()
    {
        POINT p; GetCursorPos(out p); return new Point(p.X, p.Y);
    }
}

// 픽셀을 빠르게 읽기 위한 래퍼 (LockBits)
class Frame
{
    public int Width, Height;
    byte[] px; int stride;

    public Frame(Bitmap bmp)
    {
        Width = bmp.Width; Height = bmp.Height;
        BitmapData d = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = d.Stride;
        px = new byte[stride * Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        bmp.UnlockBits(d);
    }

    public void Get(int x, int y, out int r, out int g, out int b)
    {
        int i = y * stride + x * 4;
        b = px[i]; g = px[i + 1]; r = px[i + 2];
    }
}

class Box { public double X, Y; public double SX, SY; public int N; }


// ---- 문자열 (영어/한국어) ----
static class T
{
    public static string Lang = "en";
    static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>
    {
        { "app",          new[] { "Mini Cozy Auto", "Mini Cozy 자동" } },
        { "running",      new[] { "Running", "동작 중" } },
        { "paused",       new[] { "Paused", "일시정지" } },
        { "busy",         new[] { "Working...", "처리 중..." } },
        { "noGame",       new[] { "Game not found", "게임 창을 못 찾음" } },
        { "needCal",      new[] { "Set up positions first", "위치 설정 먼저 해줘" } },
        { "delivery",     new[] { "Delivery", "택배" } },
        { "turntable",    new[] { "Turntable", "턴테이블" } },
        { "pending",      new[] { "Ready - collects when idle", "받을 것 있음 (PC 안 쓸 때)" } },
        { "soon",         new[] { "Soon (when idle)", "곧 (PC 안 쓸 때)" } },
        { "minLeft",      new[] { "{0} min left", "{0}분 남음" } },
        { "secLeft",      new[] { "{0} sec left", "{0}초 남음" } },
        { "off",          new[] { "Off", "끔" } },
        { "recent",       new[] { "Recent", "최근" } },
        { "settings",     new[] { "SETTINGS", "설정" } },
        { "checkMin",     new[] { "Delivery check (min)", "택배 확인 주기 (분)" } },
        { "ttMin",        new[] { "Turntable interval (min)", "턴테이블 주기 (분)" } },
        { "idleSec",      new[] { "Wait until idle (sec)", "PC 안 쓸 때 대기 (초)" } },
        { "ttEnable",     new[] { "Auto-click turntable", "턴테이블 자동 클릭" } },
        { "language",     new[] { "Language", "언어" } },
        { "toTray",       new[] { "Hide to tray", "트레이로 숨기기" } },
        { "closeTray",    new[] { "X button hides to tray instead of exiting", "X 누르면 종료 대신 트레이로 숨기기" } },
        { "fsEnable",     new[] { "Collect during fullscreen (video may pause 1-2s)", "전체화면 중에도 받기 (영상이 1~2초 끊김)" } },
        { "apply",        new[] { "Apply", "적용" } },
        { "collectNow",   new[] { "Collect now", "지금 받기" } },
        { "pause",        new[] { "Pause", "일시정지" } },
        { "resume",       new[] { "Resume", "다시 시작" } },
        { "calibrate",    new[] { "Set positions", "위치 설정" } },
        { "test",         new[] { "Test capture", "테스트 캡처" } },
        { "folder",       new[] { "Open folder", "폴더 열기" } },
        { "exit",         new[] { "Exit", "종료" } },
        { "openWindow",   new[] { "Open window", "창 열기" } },
        { "alreadyBusy",  new[] { "Already working on it.", "이미 처리 중이야." } },
        { "alreadyRun",   new[] { "Already running. Check the tray icon.", "이미 실행 중이야. 트레이 아이콘을 확인해줘." } },
        { "firstRun",     new[] { "First run: set the game panel position first.\nKeep the game open and press OK.", "처음 실행이라 게임 패널 위치를 먼저 잡아야 해.\n게임을 켜둔 상태에서 확인을 눌러줘." } },
        { "calTitle",     new[] { "Set positions", "위치 설정" } },
        { "calT1",        new[] { "Step 1 of 3 · Top-left corner", "1 / 3 단계 · 왼쪽 위 모서리" } },
        { "calD1",        new[] { "Move your mouse to the TOP-LEFT corner of the game window (the purple screen, including its title bar).\nDon't click - just leave the cursor there and press Enter.", "게임 화면(제목줄 포함, 보라색 화면 전체)의 왼쪽 위 끝에 마우스를 올려두세요.\n클릭하지 말고, 커서를 그대로 둔 채 키보드 Enter를 누르면 돼요." } },
        { "calT2",        new[] { "Step 2 of 3 · Bottom-right corner", "2 / 3 단계 · 오른쪽 아래 모서리" } },
        { "calD2",        new[] { "Now move the mouse to the BOTTOM-RIGHT corner of the game window (below the bottom buttons) and press Enter.", "이번엔 게임 화면의 오른쪽 아래 끝(맨 아래 버튼들보다 아래)에 마우스를 올리고 Enter를 누르세요." } },
        { "calT3",        new[] { "Step 3 of 3 · Turntable", "3 / 3 단계 · 턴테이블" } },
        { "calD3",        new[] { "Move the mouse to the CENTER of the turntable in your room (the box with a record on top) and press Enter.\nPress S to keep the current turntable position.", "방 안의 턴테이블(레코드판이 올려진 상자) 한가운데에 마우스를 올리고 Enter를 누르세요.\n턴테이블 위치를 그대로 쓰려면 S를 누르세요." } },
        { "calKeys",      new[] { "Enter: next   ·   Esc: cancel", "Enter: 다음   ·   Esc: 취소" } },
        { "calKeys1",     new[] { "Enter: next   ·   T: turntable only (keep panel)   ·   Esc: cancel", "Enter: 다음   ·   T: 턴테이블만 다시 잡기   ·   Esc: 취소" } },
        { "calKeys3",     new[] { "Enter: save   ·   S: keep turntable   ·   Esc: cancel", "Enter: 저장   ·   S: 턴테이블 그대로   ·   Esc: 취소" } },
        { "calBad",       new[] { "That size looks wrong - let's start over.", "크기가 이상해요. 처음부터 다시 할게요." } },
        { "calNoGame",    new[] { "Game window not found. Start the game first. (Esc to close)", "게임 창을 못 찾음. 게임 켜고 다시 해줘. (Esc로 닫기)" } },
        { "calSaved",     new[] { "Panel saved", "패널 저장 완료" } },
        { "calTTSaved",   new[] { " + turntable saved", " + 턴테이블 저장 완료" } },
        { "calTTOut",     new[] { " (turntable was outside the panel - not saved)", " (턴테이블이 패널 밖이라 저장 안 함)" } },
        { "testResult",   new[] { "Panel {0}x{1} at ({2},{3})\nGauge green (delivery ready): {4}\n\nSaved test_capture.png - check the marks line up:\nred dots = gauge, red boxes = box area / note counter, green circle = turntable", "패널 {0}x{1} ({2},{3})\n게이지 초록(택배 있음): {4}\n\ntest_capture.png 저장함 - 표시가 맞는지 확인해줘:\n빨간 점=게이지, 빨간 네모=상자 영역/음표 숫자, 초록 원=턴테이블" } },
        { "error",        new[] { "Error: ", "오류: " } },
        { "logStart",     new[] { "Started - delivery {0} min / turntable {1} / idle {2} sec", "시작 - 택배 {0}분 / 턴테이블 {1} / 입력 없음 {2}초" } },
        { "logSettings",  new[] { "Settings - delivery {0} min / turntable {1} / idle {2} sec", "설정 변경 - 택배 {0}분 / 턴테이블 {1} / 입력 없음 {2}초" } },
        { "logGauge",     new[] { "Delivery ready -> right-click gauge", "택배 있음 → 게이지 우클릭" } },
        { "logBoxes",     new[] { "Clicked {0} box(es)", "택배 상자 클릭 {0}회 완료" } },
        { "logTT",        new[] { "Turntable: {0} clicks -> {1} notes", "턴테이블 클릭 {0}회 → 음표 {1}개" } },
        { "logInterrupt", new[] { "Mouse moved -> turntable stopped", "마우스 움직임 감지 → 턴테이블 중단" } },
        { "warnTT",       new[] { "Turntable didn't respond to clicks ({0}x) - check its position", "턴테이블이 클릭에 반응이 없음 ({0}회) - 턴테이블 위치 다시 잡아줘" } },
        { "warnBox",      new[] { "Released the delivery but couldn't find the boxes - send a Test capture with boxes on the floor", "택배를 꺼냈는데 상자를 못 찾음 - 상자 떨어진 상태로 테스트 캡처 보내줘" } },
        { "logOpened",    new[] { "Opened {0} delivery box(es)", "택배 {0}개 열었음" } },
        { "logPaused",    new[] { "Paused", "일시정지" } },
        { "logResumed",   new[] { "Resumed", "다시 시작" } },
        { "logCal",       new[] { "Positions: ", "위치 설정: " } },
        { "minUnit",      new[] { "{0} min", "{0}분" } },
    };

    public static string S(string key)
    {
        string[] v;
        if (!D.TryGetValue(key, out v)) return key;
        return Lang == "ko" ? v[1] : v[0];
    }

    public static string F(string key, params object[] args) { return string.Format(S(key), args); }

    public static string FontName { get { return Lang == "ko" ? "맑은 고딕" : "Segoe UI"; } }
}

static class Settings
{
    public static string Dir = AppDomain.CurrentDomain.BaseDirectory;
    public static int CheckSeconds = 1800;      // 택배 확인 주기
    public static int TurntableSeconds = 1500;  // 턴테이블 주기
    public static int IdleSeconds = 90;         // 이 시간 이상 입력 없을 때만 클릭
    public static bool Turntable = true;
    public static bool Fullscreen = false;      // 전체화면 중에도 받기
    public static bool CloseToTray = true;      // X 누르면 트레이로
    public static int TTMaxMiss = 10;           // 연속으로 이만큼 안 나오면 멈춤
    public static int TTMaxTotal = 300;         // 안전장치

    public static string P(string name) { return Path.Combine(Dir, name); }

    public static void Load()
    {
        string f = P("settings.ini");
        if (!File.Exists(f)) { Save(); return; }
        foreach (string raw in File.ReadAllLines(f))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.IndexOf('=') < 0) continue;
            string k = line.Substring(0, line.IndexOf('=')).Trim().ToLowerInvariant();
            string v = line.Substring(line.IndexOf('=') + 1).Trim();
            if (k == "language") { T.Lang = v.ToLowerInvariant() == "ko" ? "ko" : "en"; continue; }
            double n;
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) continue;
            if (k == "check_minutes") CheckSeconds = Math.Max(60, (int)(n * 60));
            else if (k == "turntable_minutes") TurntableSeconds = Math.Max(60, (int)(n * 60));
            else if (k == "idle_seconds") IdleSeconds = Math.Max(10, (int)n);
            else if (k == "turntable") Turntable = n != 0;
            else if (k == "fullscreen") Fullscreen = n != 0;
            else if (k == "close_to_tray") CloseToTray = n != 0;
        }
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(P("settings.ini"),
                "; Mini Cozy Auto settings (also editable in the app window)\r\n" +
                "language=" + T.Lang + "\r\n" +
                "check_minutes=" + (CheckSeconds / 60) + "\r\n" +
                "turntable_minutes=" + (TurntableSeconds / 60) + "\r\n" +
                "idle_seconds=" + IdleSeconds + "\r\n" +
                "turntable=" + (Turntable ? 1 : 0) + "\r\n" +
                "fullscreen=" + (Fullscreen ? 1 : 0) + "\r\n" +
                "close_to_tray=" + (CloseToTray ? 1 : 0) + "\r\n", new UTF8Encoding(true));
        }
        catch { }
    }

    public static bool HasPanel() { return File.Exists(P("panel.json")); }

    // panel.json / turntable_pos.json 에서 숫자 읽기
    public static double Num(string json, string key, double def)
    {
        Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*(-?[0-9.]+)");
        if (!m.Success) return def;
        return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    public static string Read(string name)
    {
        string f = P(name);
        return File.Exists(f) ? File.ReadAllText(f) : null;
    }
}

// 게임이 남기는 Player.log 읽기 (읽기만 함). 턴테이블 LP 획득/부족, 레벨업/박스 열기가 찍힘
static class GameLog
{
    public static string LogPath
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Directory.GetParent(local).FullName, "LocalLow", "TesseractStudio", "MiniCozyRoom", "Player.log");
        }
    }

    public static bool Available { get { try { return File.Exists(LogPath); } catch { return false; } } }

    public static long Mark() { try { return new FileInfo(LogPath).Length; } catch { return -1; } }

    // pos 이후에 새로 쓰인 내용
    public static string ReadFrom(ref long pos)
    {
        try
        {
            using (FileStream fs = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (pos < 0 || fs.Length < pos) pos = 0;   // 게임 재시작으로 로그가 새로 생긴 경우
                fs.Seek(pos, SeekOrigin.Begin);
                byte[] buf = new byte[fs.Length - pos];
                int n = 0;
                while (n < buf.Length) { int r = fs.Read(buf, n, buf.Length - n); if (r <= 0) break; n += r; }
                pos += n;
                return Encoding.UTF8.GetString(buf, 0, n);
            }
        }
        catch { return ""; }
    }

    public static int Count(string text, string needle)
    {
        int c = 0, i = 0;
        while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { c++; i += needle.Length; }
        return c;
    }
}

static class Game
{
    // 위치 (패널 크기 대비 비율)
    public const double GaugeY = 0.064;
    public static readonly double[] GaugeSampleX = { 0.17, 0.21, 0.25, 0.29, 0.33 };
    public const double GaugeClickX = 0.25;
    // 상자 찾는 범위: 방마다 떨어지는 곳이 달라서 방 전체 + 그 아래까지
    public const double BoxX1 = 0.03, BoxX2 = 0.97, BoxY1 = 0.15, BoxY2 = 0.56;
    public const double CntX1 = 0.80, CntX2 = 0.95, CntY1 = 0.056, CntY2 = 0.072;
    public static readonly PointF DefaultTT = new PointF(0.757f, 0.397f);

    public static bool UserInterrupted;

    public static IntPtr Window()
    {
        foreach (Process p in Process.GetProcessesByName("MiniCozyRoom"))
            if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
        return IntPtr.Zero;
    }

    public static Rectangle Client(IntPtr h)
    {
        W.RECT r; W.GetClientRect(h, out r);
        W.POINT p = new W.POINT(); W.ClientToScreen(h, ref p);
        return new Rectangle(p.X, p.Y, r.R, r.B);
    }

    // 패널(실제 보이는 게임 화면)의 화면 좌표
    public static Rectangle Panel(IntPtr h)
    {
        string j = Settings.Read("panel.json");
        if (j == null) throw new Exception(T.S("needCal"));
        Rectangle c = Client(h);
        return new Rectangle(c.X + (int)Settings.Num(j, "X", 0), c.Y + (int)Settings.Num(j, "Y", 0),
                             (int)Settings.Num(j, "W", 0), (int)Settings.Num(j, "H", 0));
    }

    public static PointF TurntableXY()
    {
        string j = Settings.Read("turntable_pos.json");
        if (j == null) return DefaultTT;
        return new PointF((float)Settings.Num(j, "FX", DefaultTT.X), (float)Settings.Num(j, "FY", DefaultTT.Y));
    }

    public static Bitmap Capture(Rectangle r)
    {
        Bitmap bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);
        return bmp;
    }

    // 창을 앞으로 안 꺼내고 패널 캡처
    public static Frame BgPanel(IntPtr h)
    {
        string j = Settings.Read("panel.json");
        Rectangle c = Client(h);
        using (Bitmap full = new Bitmap(c.Width, c.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(full))
            {
                IntPtr hdc = g.GetHdc();
                W.PrintWindow(h, hdc, 2);
                g.ReleaseHdc(hdc);
            }
            Rectangle pr = new Rectangle((int)Settings.Num(j, "X", 0), (int)Settings.Num(j, "Y", 0),
                                         (int)Settings.Num(j, "W", 0), (int)Settings.Num(j, "H", 0));
            pr.Intersect(new Rectangle(0, 0, c.Width, c.Height));
            using (Bitmap crop = full.Clone(pr, PixelFormat.Format32bppArgb)) return new Frame(crop);
        }
    }

    public static Frame Shot(Rectangle panel)
    {
        using (Bitmap b = Capture(panel)) return new Frame(b);
    }

    public static bool GaugeGreen(Frame f)
    {
        int n = 0, r, g, b;
        foreach (double fx in GaugeSampleX)
        {
            f.Get((int)(f.Width * fx), (int)(f.Height * GaugeY), out r, out g, out b);
            if (g - Math.Max(r, b) > 30) n++;
        }
        return n >= 3;
    }

    // ---- 상자 찾기: 우클릭 전후 화면 비교 ----
    // 방 안에서 원래 움직이는 것(촛불, 조명, 캐릭터 등)은 우클릭 전에 미리 찾아서 빼고,
    // 새로 생긴 덩어리만 상자 후보로 봄. 클릭 후 게임 로그로 진짜 상자였는지 확인.
    public class Grid { public List<int> Xs = new List<int>(), Ys = new List<int>(); public int Step; }

    public static Grid MakeGrid(int w, int h)
    {
        Grid g = new Grid();
        g.Step = Math.Max(3, w / 190);
        for (int x = (int)(w * BoxX1); x < (int)(w * BoxX2); x += g.Step) g.Xs.Add(x);
        for (int y = (int)(h * BoxY1); y < (int)(h * BoxY2); y += g.Step) g.Ys.Add(y);
        return g;
    }

    public static bool[,] DiffMask(Frame a, Frame b, Grid g)
    {
        bool[,] m = new bool[g.Ys.Count, g.Xs.Count];
        int r1, g1, b1, r2, g2, b2;
        for (int i = 0; i < g.Ys.Count; i++)
            for (int j = 0; j < g.Xs.Count; j++)
            {
                int x = Math.Min(g.Xs[j], Math.Min(a.Width, b.Width) - 1), y = Math.Min(g.Ys[i], Math.Min(a.Height, b.Height) - 1);
                a.Get(x, y, out r1, out g1, out b1);
                b.Get(x, y, out r2, out g2, out b2);
                m[i, j] = Math.Abs(r1 - r2) + Math.Abs(g1 - g2) + Math.Abs(b1 - b2) >= 90;
            }
        return m;
    }

    // 원래 움직이는 곳 = 몇 장 사이에 바뀐 칸 (주변 2칸까지 넓힘)
    public static bool[,] AnimMask(List<Frame> frames, Grid g)
    {
        int ny = g.Ys.Count, nx = g.Xs.Count;
        bool[,] raw = new bool[ny, nx];
        for (int k = 1; k < frames.Count; k++)
        {
            bool[,] d = DiffMask(frames[0], frames[k], g);
            for (int i = 0; i < ny; i++) for (int j = 0; j < nx; j++) if (d[i, j]) raw[i, j] = true;
        }
        bool[,] m = new bool[ny, nx];
        for (int i = 0; i < ny; i++)
            for (int j = 0; j < nx; j++)
            {
                if (!raw[i, j]) continue;
                for (int di = -2; di <= 2; di++)
                    for (int dj = -2; dj <= 2; dj++)
                    {
                        int a = i + di, b = j + dj;
                        if (a >= 0 && a < ny && b >= 0 && b < nx) m[a, b] = true;
                    }
            }
        return m;
    }

    public static List<Box> FindNewBoxes(Frame before, Frame now, bool[,] anim, List<PointF> bad, Grid g)
    {
        bool[,] d = DiffMask(before, now, g);
        double radius = now.Width * 0.035;
        List<Box> boxes = new List<Box>();
        for (int i = 0; i < g.Ys.Count; i++)
            for (int j = 0; j < g.Xs.Count; j++)
            {
                if (!d[i, j] || (anim != null && anim[i, j])) continue;
                int x = g.Xs[j], y = g.Ys[i];
                bool skip = false;
                foreach (PointF bp in bad) if (Math.Abs(bp.X - x) < radius * 1.5 && Math.Abs(bp.Y - y) < radius * 1.5) { skip = true; break; }
                if (skip) continue;
                Box found = null;
                foreach (Box bx in boxes)
                    if (Math.Abs(bx.X - x) < radius && Math.Abs(bx.Y - y) < radius) { found = bx; break; }
                if (found != null) { found.SX += x; found.SY += y; found.N++; found.X = found.SX / found.N; found.Y = found.SY / found.N; }
                else boxes.Add(new Box { X = x, Y = y, SX = x, SY = y, N = 1 });
            }
        boxes.RemoveAll(bx => bx.N < 25);   // 상자 조각 하나 ≈ 60칸 이상, 잔떨림은 작음
        boxes.Sort((p1, p2) => p2.N.CompareTo(p1.N));
        return boxes;
    }

    // 음표 숫자 영역의 흰 글자 모양
    public static string CounterSig(Frame f)
    {
        StringBuilder sb = new StringBuilder();
        int r, g, b;
        for (int y = (int)(f.Height * CntY1); y < (int)(f.Height * CntY2); y += 2)
            for (int x = (int)(f.Width * CntX1); x < (int)(f.Width * CntX2); x += 2)
            {
                f.Get(x, y, out r, out g, out b);
                sb.Append(r > 180 && g > 180 && b > 180 ? '1' : '0');
            }
        return sb.ToString();
    }

    public static int SigDiff(string a, string b)
    {
        if (a.Length != b.Length) return 9999;
        int d = 0;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) d++;
        return d;
    }

    public static void Click(int x, int y, bool right)
    {
        W.SetCursorPos(x, y);
        Thread.Sleep(80);
        W.mouse_event(right ? 0x0008u : 0x0002u, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        W.mouse_event(right ? 0x0010u : 0x0004u, 0, 0, 0, UIntPtr.Zero);
    }

    public static void SetFront(IntPtr h)
    {
        W.keybd_event(0x12, 0, 0, UIntPtr.Zero);
        W.keybd_event(0x12, 0, 2, UIntPtr.Zero);
        W.SetForegroundWindow(h);
    }

    public static bool FullscreenForeground(IntPtr game)
    {
        IntPtr fg = W.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == game) return false;
        StringBuilder sb = new StringBuilder(256);
        W.GetClassName(fg, sb, 256);
        string cls = sb.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
        W.RECT r; W.GetWindowRect(fg, out r);
        Rectangle s = Screen.FromHandle(fg).Bounds;
        return r.L <= s.Left && r.T <= s.Top && r.R >= s.Right && r.B >= s.Bottom;
    }

    // 게임 창을 잠깐 앞으로 꺼내서 작업하고 되돌림
    public static T UseWindow<T>(IntPtr h, Func<Rectangle, T> action)
    {
        IntPtr prevFg = W.GetForegroundWindow();
        Point cur = W.Cursor();
        bool wasMin = W.IsIconic(h);
        bool moved = false;
        UserInterrupted = false;
        try
        {
            if (prevFg != h || wasMin)
            {
                if (wasMin) W.ShowWindow(h, 9);
                SetFront(h);
                moved = true;
                Thread.Sleep(700);
            }
            Rectangle panel = Panel(h);
            return action(panel);
        }
        finally
        {
            if (!UserInterrupted)
            {
                if (moved)
                {
                    if (wasMin) W.ShowWindow(h, 6);
                    if (prevFg != IntPtr.Zero && prevFg != h && W.IsWindow(prevFg)) SetFront(prevFg);
                }
                W.SetCursorPos(cur.X, cur.Y);
            }
        }
    }

    // 택배: 게이지 초록이면 우클릭 → 상자 클릭
    public static bool BoxMissed;   // 우클릭은 했는데 상자를 못 찾음 (상자 범위 밖에 떨어졌을 가능성)

    public static int Collect(Rectangle p, Action<string> log)
    {
        BoxMissed = false;
        Frame f0 = Shot(p);
        if (!GaugeGreen(f0)) return 0;

        // 우클릭 전에 원래 움직이는 곳 파악 (약 1.2초)
        Grid g = MakeGrid(f0.Width, f0.Height);
        List<Frame> frames = new List<Frame> { f0 };
        for (int k = 0; k < 3; k++) { Thread.Sleep(400); frames.Add(Shot(p)); }
        bool[,] anim = AnimMask(frames, g);
        Frame before = frames[frames.Count - 1];

        long lp = GameLog.Mark();
        bool useLog = lp >= 0;
        log(T.S("logGauge"));
        Click(p.X + (int)(p.Width * GaugeClickX), p.Y + (int)(p.Height * GaugeY), true);
        Thread.Sleep(2500);   // 상자가 떨어지는 연출이 끝나야 클릭이 먹힘

        int clicks = 0, opened = 0;
        string lastLv = null;
        List<PointF> bad = new List<PointF>();
        List<PointF> failedOnce = new List<PointF>();
        for (int i = 0; i < 15; i++)
        {
            List<Box> boxes = FindNewBoxes(before, Shot(p), anim, bad, g);
            if (boxes.Count == 0) break;
            Box t = boxes[0];
            Click(p.X + (int)t.X, p.Y + (int)t.Y, false);
            clicks++;
            Thread.Sleep(900);
            if (useLog)
            {
                string txt = GameLog.ReadFrom(ref lp);
                int o = GameLog.Count(txt, "박스를 열었습니다");
                Match lv = Regex.Match(txt, "현재레벨 : (\\d+)", RegexOptions.RightToLeft);
                if (lv.Success) lastLv = lv.Groups[1].Value;
                opened += o;
                if (o > 0) { Thread.Sleep(700); continue; }   // 상자 열리는 연출 중엔 클릭이 씹혀서 잠깐 대기
                // 안 열렸으면: 연출 때문에 씹혔을 수 있으니 같은 자리 한 번 더 시도,
                // 두 번 연속 안 열리면 상자가 아닌 것(움직이는 물건 등)으로 보고 그 자리는 무시
                PointF here = new PointF((float)t.X, (float)t.Y);
                double rr = p.Width * 0.05;
                int idx = failedOnce.FindIndex(q => Math.Abs(q.X - here.X) < rr && Math.Abs(q.Y - here.Y) < rr);
                if (idx >= 0) { failedOnce.RemoveAt(idx); bad.Add(here); }
                else { failedOnce.Add(here); Thread.Sleep(1000); }
            }
        }
        if (useLog)
        {
            if (opened > 0) log(T.F("logOpened", opened) + (lastLv != null ? " (Lv." + lastLv + ")" : ""));
            else BoxMissed = true;
        }
        else if (clicks == 0) BoxMissed = true;
        return clicks;
    }

    // 턴테이블: 음표 나오면 계속, 연속 N번 안 나오면 멈춤
    // 턴테이블: 결과 { 받은 음표, 클릭 수, 상태(0=다 받음, 1=클릭에 반응 없음, 2=중단/상한) }
    public static int[] Turntable(Rectangle p, Action<string> log)
    {
        PointF t = TurntableXY();
        int tx = p.X + (int)(p.Width * t.X), ty = p.Y + (int)(p.Height * t.Y);
        int notes = 0, total = 0, status = 2;

        // 게임 로그가 있으면: "LP 획득" 줄을 세고, "LP가 부족" 나오면 바로 멈춤 (정확)
        if (GameLog.Available)
        {
            long pos = GameLog.Mark();
            // 빠르게 연타 (약 0.15초 간격). 반응 없음 판단은 클릭 수가 아니라 시간으로:
            // 4초 동안 로그에 아무것도 안 찍히면 멈춤, 전체는 최대 4분
            Stopwatch all = Stopwatch.StartNew(), quiet = Stopwatch.StartNew();
            W.SetCursorPos(tx, ty);
            Thread.Sleep(80);
            while (all.ElapsedMilliseconds < 240000)
            {
                if (total > 0 && Interrupted(tx, ty, log)) break;
                W.mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(40);
                W.mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
                total++;
                Thread.Sleep(110);
                string txt = GameLog.ReadFrom(ref pos);
                int got = GameLog.Count(txt, "LP 획득");
                bool empty = txt.IndexOf("LP가 부족", StringComparison.Ordinal) >= 0;
                notes += got;
                if (got > 0 || empty) quiet.Restart();
                if (empty)
                {
                    // 마지막 클릭들 결과까지 반영
                    Thread.Sleep(300);
                    notes += GameLog.Count(GameLog.ReadFrom(ref pos), "LP 획득");
                    status = 0; break;
                }
                if (quiet.ElapsedMilliseconds > 4000) { status = notes > 0 ? 0 : 1; break; }
            }
            return new int[] { notes, total, status };
        }

        // 로그가 없으면: 화면의 음표 숫자가 바뀌는지로 판단
        string last = CounterSig(Shot(p));
        int miss = 0;
        while (miss < Settings.TTMaxMiss && total < Settings.TTMaxTotal)
        {
            if (total > 0 && Interrupted(tx, ty, log)) break;
            Click(tx, ty, false);
            total++;
            Thread.Sleep(500);
            string sig = CounterSig(Shot(p));
            if (SigDiff(last, sig) > 4) { notes++; miss = 0; last = sig; }
            else miss++;
        }
        if (miss >= Settings.TTMaxMiss) status = notes > 0 ? 0 : 1;
        return new int[] { notes, total, status };
    }

    static bool Interrupted(int tx, int ty, Action<string> log)
    {
        Point c = W.Cursor();
        if (Math.Abs(c.X - tx) > 15 || Math.Abs(c.Y - ty) > 15)
        { UserInterrupted = true; log(T.S("logInterrupt")); return true; }
        return false;
    }
}



class Engine
{
    public volatile bool Paused, NowRequested, Busy, Quit, GameFound;
    public DateTime NextDelivery = DateTime.Now, TTNext = DateTime.Now;
    DateTime? ttLast;
    bool needDelivery;
    int ttZero;
    public string LastMsg = "", Warn = "";
    string ttWarn = "";
    public Action<string> OnWarn;
    readonly object logLock = new object();

    public bool DeliveryPending { get { return needDelivery; } }

    public void Log(string msg)
    {
        LastMsg = msg;
        string line = "[" + DateTime.Now.ToString("MM-dd HH:mm:ss") + "] " + msg + "\r\n";
        lock (logLock)
        {
            try
            {
                string f = Settings.P("minicozy.log");
                if (File.Exists(f) && new FileInfo(f).Length > 1024 * 1024) { File.Copy(f, f + ".old", true); File.Delete(f); }
                File.AppendAllText(f, line, Encoding.UTF8);
            }
            catch { }
        }
    }

    static string TTText() { return Settings.Turntable ? T.F("minUnit", Settings.TurntableSeconds / 60) : T.S("off"); }

    public void ApplySettings()
    {
        DateTime now = DateTime.Now;
        if (NextDelivery > now.AddSeconds(Settings.CheckSeconds)) NextDelivery = now.AddSeconds(Settings.CheckSeconds);
        if (TTNext > now.AddSeconds(Settings.TurntableSeconds)) TTNext = now.AddSeconds(Settings.TurntableSeconds);
        Log(T.F("logSettings", Settings.CheckSeconds / 60, TTText(), Settings.IdleSeconds));
    }

    public string StateText()
    {
        if (Busy) return T.S("busy");
        if (Paused) return T.S("paused");
        if (!GameFound) return T.S("noGame");
        if (!Settings.HasPanel()) return T.S("needCal");
        return T.S("running");
    }

    public static string Remain(DateTime t)
    {
        TimeSpan d = t - DateTime.Now;
        if (d.TotalSeconds <= 0) return T.S("soon");
        return t.ToString("HH:mm") + "  ·  " + (d.TotalMinutes >= 1 ? T.F("minLeft", (int)d.TotalMinutes) : T.F("secLeft", (int)d.TotalSeconds));
    }

    public string DeliveryText() { return needDelivery ? T.S("pending") : Remain(NextDelivery); }
    public string TurntableText() { return Settings.Turntable ? Remain(TTNext) : T.S("off"); }
    public string RecentText() { return Warn != "" ? Warn : (LastMsg != "" ? LastMsg : "-"); }

    public void Run()
    {
        Log("v" + Program.Version + " " + T.F("logStart", Settings.CheckSeconds / 60, TTText(), Settings.IdleSeconds));
        while (!Quit)
        {
            try { Tick(); }
            catch (Exception e) { Log(T.S("error") + e.Message); }
            for (int i = 0; i < 20 && !Quit && !NowRequested; i++) Thread.Sleep(500);
        }
    }

    void Tick()
    {
        bool force = NowRequested;
        NowRequested = false;
        if (Paused && !force) return;
        IntPtr h = Game.Window();
        GameFound = h != IntPtr.Zero;
        if (h == IntPtr.Zero) { if (force) Log(T.S("noGame")); return; }
        if (!Settings.HasPanel()) { if (force) Log(T.S("needCal")); return; }

        bool doDel, doTT;
        if (force) { doDel = true; doTT = Settings.Turntable; }
        else
        {
            DateTime now = DateTime.Now;
            if (!needDelivery && now >= NextDelivery)
            {
                bool need = true;
                if (!W.IsIconic(h))
                {
                    try { Frame f = Game.BgPanel(h); need = Game.GaugeGreen(f); }
                    catch { need = true; }
                }
                if (need) needDelivery = true; else NextDelivery = now.AddSeconds(Settings.CheckSeconds);
            }
            doDel = needDelivery;
            doTT = Settings.Turntable && now >= TTNext;
            if (!doDel && !doTT) return;
            if (W.IdleMs() < Settings.IdleSeconds * 1000) return;
            if (!Settings.Fullscreen && Game.FullscreenForeground(h)) return;
        }

        Busy = true;
        try { Cycle(h, doDel, doTT); }
        finally { Busy = false; }
    }

    void Cycle(IntPtr h, bool doDel, bool doTT)
    {
        int boxClicks = 0;
        int[] tt = null;
        Game.UseWindow<bool>(h, p =>
        {
            if (doDel) boxClicks = Game.Collect(p, Log);
            if (doTT) tt = Game.Turntable(p, Log);
            return true;
        });
        if (doDel)
        {
            if (boxClicks > 0) Log(T.F("logBoxes", boxClicks));
            if (!Game.BoxMissed && boxClicks > 0 && Warn == T.S("warnBox")) Warn = "";
            if (Game.BoxMissed)
            {
                string w = T.S("warnBox");
                Warn = w; Log("!!! " + w);
                if (OnWarn != null) OnWarn(w);
            }
            needDelivery = false;
            NextDelivery = DateTime.Now.AddSeconds(Settings.CheckSeconds);
        }
        if (doTT)
        {
            string elapsed = ttLast.HasValue ? ((int)(DateTime.Now - ttLast.Value).TotalSeconds).ToString() : "";
            ttLast = DateTime.Now;
            int notes = tt != null ? tt[0] : 0, clk = tt != null ? tt[1] : 0;
            TTNext = DateTime.Now.AddSeconds(Settings.TurntableSeconds);
            Log(T.F("logTT", clk, notes));
            try
            {
                string csv = Settings.P("turntable_log.csv");
                if (!File.Exists(csv)) File.WriteAllText(csv, "time,planned_sec,actual_sec,clicks,notes\r\n", new UTF8Encoding(true));
                File.AppendAllText(csv, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "," + Settings.TurntableSeconds + "," + elapsed + "," + clk + "," + notes + "\r\n");
            }
            catch { }
            int st = tt != null && tt.Length > 2 ? tt[2] : 0;
            if (st == 1 && !Game.UserInterrupted) ttZero++; else if (notes > 0) ttZero = 0;
            // 로그로 확인할 때는 한 번만 반응이 없어도 확실하니 바로 알림
            if (ttZero >= (GameLog.Available ? 1 : 2))
            {
                string w = T.F("warnTT", ttZero);
                bool isNew = Warn == "";
                Warn = w; ttWarn = w; Log("!!! " + w);
                if (isNew && OnWarn != null) OnWarn(w);
            }
            else if (ttWarn != "" && Warn == ttWarn) { Warn = ""; ttWarn = ""; }
        }
    }
}

// ---- 디자인 ----
static class Theme
{
    public static readonly Color Bg = Color.FromArgb(28, 26, 39);
    public static readonly Color Card = Color.FromArgb(40, 36, 56);
    public static readonly Color Input = Color.FromArgb(30, 27, 43);
    public static readonly Color Accent = Color.FromArgb(139, 108, 240);
    public static readonly Color AccentHover = Color.FromArgb(158, 131, 245);
    public static readonly Color Hover = Color.FromArgb(54, 49, 75);
    public static readonly Color Text = Color.FromArgb(237, 234, 246);
    public static readonly Color Sub = Color.FromArgb(163, 159, 184);
    public static readonly Color Green = Color.FromArgb(107, 216, 138);
    public static readonly Color Yellow = Color.FromArgb(255, 196, 84);
    public static readonly Color Red = Color.FromArgb(255, 120, 110);

    public static Font F(float size, FontStyle st) { return new Font(T.FontName, size, st); }

    public static RoundButton Btn(string text, bool primary)
    {
        RoundButton b = new RoundButton();
        b.Text = text;
        b.Fill = primary ? Accent : Card;
        b.HoverFill = primary ? AccentHover : Hover;
        b.DownFill = primary ? Accent : Input;
        b.ForeColor = Text;
        b.Font = F(9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
        return b;
    }

    public static System.Drawing.Drawing2D.GraphicsPath RoundRect(Rectangle rc, int r)
    {
        System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath();
        r = Math.Max(1, Math.Min(r, Math.Min(rc.Width, rc.Height) / 2));
        gp.AddArc(rc.X, rc.Y, r * 2, r * 2, 180, 90);
        gp.AddArc(rc.Right - r * 2, rc.Y, r * 2, r * 2, 270, 90);
        gp.AddArc(rc.Right - r * 2, rc.Bottom - r * 2, r * 2, r * 2, 0, 90);
        gp.AddArc(rc.X, rc.Bottom - r * 2, r * 2, r * 2, 90, 90);
        gp.CloseFigure();
        return gp;
    }
}

// 둥근 버튼
class RoundButton : Button
{
    public Color Fill = Theme.Card, HoverFill = Theme.Hover, DownFill = Theme.Input;
    public int Radius = 9;
    bool hover, down;

    public RoundButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
    }

    protected override bool ShowFocusCues { get { return false; } }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Color c = !Enabled ? Color.FromArgb(120, Fill) : (down ? DownFill : (hover ? HoverFill : Fill));
        using (System.Drawing.Drawing2D.GraphicsPath gp = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
        using (SolidBrush br = new SolidBrush(c)) g.FillPath(br, gp);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Sub, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

// 숫자 입력: [-] 값 [+]  (키보드 입력, 누르고 있으면 연속, 휠/화살표키도 됨)
class Stepper : Control
{
    RoundButton minus, plus;
    TextBox tb;
    int val, min, max, dir, held;
    bool syncing;
    System.Windows.Forms.Timer rep;

    public Stepper(int min, int max, int value)
    {
        this.min = min; this.max = max; val = Math.Max(min, Math.Min(max, value));
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        ForeColor = Theme.Text;

        tb = new TextBox();
        tb.BorderStyle = BorderStyle.None;
        tb.BackColor = Theme.Input; tb.ForeColor = Theme.Text;
        tb.TextAlign = HorizontalAlignment.Center;
        tb.MaxLength = 4;
        tb.Text = val.ToString();
        tb.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
        tb.TextChanged += (s, e) =>
        {
            if (syncing) return;
            int n;
            if (int.TryParse(tb.Text, out n) && n >= min && n <= max && n != val) { val = n; Fire(); }
        };
        tb.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { Commit(); e.Handled = true; e.SuppressKeyPress = true; }
        };
        tb.Leave += (s, e) => Commit();
        tb.MouseWheel += (s, e) => Step(e.Delta > 0 ? 1 : -1);
        Controls.Add(tb);

        minus = MakeBtn("−", -1); plus = MakeBtn("+", 1);
        rep = new System.Windows.Forms.Timer();
        rep.Tick += (s, e) => { held++; rep.Interval = held > 8 ? 40 : 90; Step(dir); };
    }

    RoundButton MakeBtn(string t, int d)
    {
        RoundButton b = new RoundButton();
        b.Text = t; b.Radius = 7;
        b.Fill = Theme.Hover; b.HoverFill = Theme.Accent; b.DownFill = Theme.AccentHover;
        b.ForeColor = Theme.Text;
        b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        b.TabStop = false;
        b.MouseDown += (s, e) => { if (e.Button != MouseButtons.Left) return; Commit(); dir = d; held = 0; Step(d); rep.Interval = 400; rep.Start(); };
        b.MouseUp += (s, e) => rep.Stop();
        b.MouseLeave += (s, e) => rep.Stop();
        Controls.Add(b);
        return b;
    }

    public int Value { get { return val; } }
    public event EventHandler Changed;

    void Fire() { if (Changed != null) Changed(this, EventArgs.Empty); }

    void ShowVal(int v) { syncing = true; tb.Text = v.ToString(); tb.SelectionStart = tb.Text.Length; syncing = false; Invalidate(); }

    void Step(int d)
    {
        int nv = Math.Max(min, Math.Min(max, val + d));
        if (nv != val) { val = nv; Fire(); }
        ShowVal(val);
    }

    // 입력 끝나면 범위 밖/빈칸 정리
    void Commit()
    {
        int n;
        if (!int.TryParse(tb.Text, out n)) n = val;
        n = Math.Max(min, Math.Min(max, n));
        if (n != val) { val = n; Fire(); }
        ShowVal(val);
    }

    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); if (tb != null) { tb.Font = Font; PerformLayout(); } }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (minus == null || plus == null || tb == null) return;
        int pad = Math.Max(2, Height / 10), bs = Height - pad * 2;
        minus.SetBounds(pad, pad, bs, bs);
        plus.SetBounds(Width - pad - bs, pad, bs, bs);
        int tx = pad + bs + 4;
        tb.SetBounds(tx, (Height - tb.PreferredHeight) / 2, Width - tx * 2, tb.PreferredHeight);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        // 비활성 TextBox는 윈도우 기본 회색으로 칠해져서 숨기고 직접 그림
        if (tb != null) tb.Visible = Enabled;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e) { if (Enabled) Step(e.Delta > 0 ? 1 : -1); base.OnMouseWheel(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (System.Drawing.Drawing2D.GraphicsPath gp = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 9))
        using (SolidBrush br = new SolidBrush(Theme.Input)) g.FillPath(br, gp);
        if (!Enabled)
            TextRenderer.DrawText(g, val.ToString(), Font, ClientRectangle, Theme.Sub, Theme.Input,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

// 둥근 모서리 카드
class Card : Panel
{
    public Card() { DoubleBuffered = true; BackColor = Theme.Card; }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int r = 12;
        using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
        using (SolidBrush br = new SolidBrush(BackColor))
        {
            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            gp.AddArc(rc.X, rc.Y, r * 2, r * 2, 180, 90);
            gp.AddArc(rc.Right - r * 2, rc.Y, r * 2, r * 2, 270, 90);
            gp.AddArc(rc.Right - r * 2, rc.Bottom - r * 2, r * 2, r * 2, 0, 90);
            gp.AddArc(rc.X, rc.Bottom - r * 2, r * 2, r * 2, 90, 90);
            gp.CloseFigure();
            e.Graphics.FillPath(br, gp);
        }
    }
}

// 위치 설정: 마우스 올리고 엔터 (왼쪽에 어디를 가리켜야 하는지 그림으로 표시)
class CalibForm : Form
{
    Label lTitle, lDesc, lKeys;
    Panel diagram;
    int step;
    Point p1, p2;
    IntPtr h;
    Rectangle client;
    Action<string> log;
    bool blink;
    System.Windows.Forms.Timer blinkTimer;

    public CalibForm(Action<string> log)
    {
        this.log = log;
        Text = T.S("app") + " - " + T.S("calTitle");
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(584, 240);
        KeyPreview = true;
        BackColor = Theme.Bg;

        diagram = new Panel();
        diagram.SetBounds(10, 10, 104, 220);
        diagram.BackColor = Theme.Bg;
        diagram.Paint += PaintDiagram;
        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(diagram, true, null);
        Controls.Add(diagram);

        lTitle = MakeLabel(126, 18, 440, 30, Theme.F(13f, FontStyle.Bold), Theme.Text);
        lDesc = MakeLabel(126, 56, 440, 120, Theme.F(10.5f, FontStyle.Regular), Theme.Text);
        lDesc.TextAlign = ContentAlignment.TopLeft;
        lKeys = MakeLabel(126, 196, 440, 26, Theme.F(9f, FontStyle.Regular), Theme.Sub);

        float k;
        using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
        if (Math.Abs(k - 1f) > 0.01f) Scale(new SizeF(k, k));

        blinkTimer = new System.Windows.Forms.Timer();
        blinkTimer.Interval = 500;
        blinkTimer.Tick += (s, e) => { blink = !blink; diagram.Invalidate(); };
        blinkTimer.Start();

        h = Game.Window();
        if (h == IntPtr.Zero) { step = -1; lTitle.Text = T.S("noGame"); lDesc.Text = T.S("calNoGame"); lKeys.Text = ""; }
        else { client = Game.Client(h); SetStep(1, ""); }
    }

    Label MakeLabel(int x, int y, int w, int hgt, Font f, Color c)
    {
        Label l = new Label();
        l.SetBounds(x, y, w, hgt); l.Font = f; l.ForeColor = c; l.BackColor = Theme.Bg;
        l.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(l);
        return l;
    }

    void SetStep(int n, string prefix)
    {
        step = n;
        lTitle.Text = T.S("calT" + n);
        lDesc.Text = prefix + T.S("calD" + n);
        lKeys.Text = T.S(n == 3 ? "calKeys3" : (n == 1 && Settings.HasPanel() ? "calKeys1" : "calKeys"));
        diagram.Invalidate();
    }

    // 작은 게임 화면 그림 + 지금 가리켜야 할 곳 표시
    void PaintDiagram(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        // 표시 동그라미가 잘리지 않게 안쪽에 그림
        int m = 12;
        g.TranslateTransform(m, m);
        int w = diagram.Width - 1 - m * 2, hh = diagram.Height - 1 - m * 2;
        Rectangle rc = new Rectangle(0, 0, w, hh);
        using (System.Drawing.Drawing2D.LinearGradientBrush lg = new System.Drawing.Drawing2D.LinearGradientBrush(rc, Color.FromArgb(92, 70, 160), Color.FromArgb(214, 170, 160), 90f))
            g.FillRectangle(lg, rc);
        using (SolidBrush dark = new SolidBrush(Color.FromArgb(60, 40, 30)))
        using (SolidBrush roof = new SolidBrush(Color.FromArgb(90, 60, 45)))
        using (SolidBrush ui = new SolidBrush(Color.FromArgb(240, 235, 225)))
        using (SolidBrush tt = new SolidBrush(Color.FromArgb(200, 170, 240)))
        {
            g.FillRectangle(ui, 4, 3, w - 30, 5);                        // 제목줄
            g.FillPolygon(roof, new Point[] { new Point(w / 2, (int)(hh * 0.15)), new Point(6, (int)(hh * 0.32)), new Point(w - 6, (int)(hh * 0.32)) });
            g.FillEllipse(dark, 10, (int)(hh * 0.28), w - 20, (int)(hh * 0.2));   // 방
            g.FillRectangle(tt, (int)(w * 0.757) - 5, (int)(hh * 0.397) - 4, 10, 8); // 턴테이블
            g.FillRectangle(ui, 6, (int)(hh * 0.70), w - 12, (int)(hh * 0.12));      // 플레이어
            for (int i = 0; i < 4; i++) g.FillRectangle(ui, 6 + i * (w - 12) / 4 + 1, (int)(hh * 0.88), (w - 12) / 4 - 3, (int)(hh * 0.09)); // 하단 버튼
        }
        Point target;
        if (step == 1) target = new Point(0, 0);
        else if (step == 2) target = new Point(w, hh);
        else if (step == 3) target = new Point((int)(w * 0.757), (int)(hh * 0.397));
        else return;
        int r = blink ? 9 : 6;
        using (Pen pen = new Pen(Color.FromArgb(255, 80, 80), 3))
            g.DrawEllipse(pen, target.X - r, target.Y - r, r * 2, r * 2);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 80, 80)))
            g.FillEllipse(b, target.X - 3, target.Y - 3, 6, 6);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) { Close(); return; }
        if (step < 1) return;
        Point c = W.Cursor();
        if (step == 3 && e.KeyCode == Keys.S) { Finish(false, c); return; }
        if (step == 1 && e.KeyCode == Keys.T && Settings.HasPanel())
        {
            // 패널은 그대로 두고 턴테이블만 (방을 바꿨을 때)
            Rectangle pr = Game.Panel(h);
            p1 = pr.Location; p2 = new Point(pr.Right, pr.Bottom);
            SetStep(3, "");
            return;
        }
        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
        if (step == 1) { p1 = c; SetStep(2, ""); }
        else if (step == 2)
        {
            p2 = c;
            if (p2.X - p1.X < 100 || p2.Y - p1.Y < 100) { SetStep(1, T.S("calBad") + "\n"); return; }
            File.WriteAllText(Settings.P("panel.json"),
                "{\r\n  \"X\": " + (p1.X - client.X) + ",\r\n  \"Y\": " + (p1.Y - client.Y) +
                ",\r\n  \"W\": " + (p2.X - p1.X) + ",\r\n  \"H\": " + (p2.Y - p1.Y) + "\r\n}\r\n", new UTF8Encoding(true));
            SetStep(3, "");
        }
        else if (step == 3) Finish(true, c);
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { blinkTimer.Stop(); base.OnFormClosed(e); }

    // 메인 창 바로 위 가운데에 띄움 (메인 창이 숨어 있으면 마우스가 있는 화면 가운데)
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Rectangle area;
        if (Owner != null && Owner.Visible && Owner.WindowState != FormWindowState.Minimized) area = Owner.Bounds;
        else area = Screen.FromPoint(W.Cursor()).WorkingArea;
        int x = area.Left + (area.Width - Width) / 2, y = area.Top + (area.Height - Height) / 2;
        Rectangle wa = Screen.FromPoint(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2)).WorkingArea;
        x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
        y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));
        Location = new Point(x, y);
    }

    void Finish(bool saveTT, Point c)
    {
        string msg = T.S("calSaved");
        if (saveTT)
        {
            double fx = (double)(c.X - p1.X) / (p2.X - p1.X), fy = (double)(c.Y - p1.Y) / (p2.Y - p1.Y);
            if (fx < 0 || fx > 1 || fy < 0 || fy > 1) msg += T.S("calTTOut");
            else
            {
                File.WriteAllText(Settings.P("turntable_pos.json"),
                    "{\r\n  \"FX\": " + fx.ToString("0.0000", CultureInfo.InvariantCulture) +
                    ",\r\n  \"FY\": " + fy.ToString("0.0000", CultureInfo.InvariantCulture) + "\r\n}\r\n", new UTF8Encoding(true));
                msg += T.S("calTTSaved");
            }
        }
        log(T.S("logCal") + msg);
        MessageBox.Show(this, msg, T.S("calTitle"));
        Close();
    }
}

// ---- 메인 창 ----
class MainForm : Form
{
    Engine eng;
    Label lState, lDot, lDelVal, lTTVal, lRecent;
    Stepper nCheck, nTT, nIdle;
    CheckBox cTT, cFS, cTray;
    RoundButton bEn, bKo;
    string selLang;
    RoundButton bPause;
    System.Windows.Forms.Timer refresh, applyTimer;
    public bool ReallyClose;
    public Action RunTest, LanguageChanged;

    const int Wd = 380, Pad = 16;

    public MainForm(Engine eng, Icon icon)
    {
        this.eng = eng;
        Text = T.S("app") + "  v" + Program.Version;
        Icon = icon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(9.5f, FontStyle.Regular);
        DoubleBuffered = true;

        int y = Pad;
        // 헤더
        L(T.S("app"), Pad, y, 200, 28, Theme.F(14f, FontStyle.Bold), Theme.Text, this);
        lDot = L("●", Wd - Pad - 150, y + 5, 18, 20, Theme.F(10f, FontStyle.Regular), Theme.Green, this);
        lState = L("", Wd - Pad - 132, y + 5, 132, 20, Theme.F(9.5f, FontStyle.Bold), Theme.Text, this);
        y += 40;

        // 상태 카드
        Card info = new Card(); info.SetBounds(Pad, y, Wd - Pad * 2, 112); Controls.Add(info);
        L(T.S("delivery"), 14, 14, 110, 22, Theme.F(9.5f, FontStyle.Regular), Theme.Sub, info);
        lDelVal = L("", 120, 14, info.Width - 134, 22, Theme.F(10f, FontStyle.Bold), Theme.Text, info);
        lDelVal.TextAlign = ContentAlignment.MiddleRight;
        L(T.S("turntable"), 14, 42, 110, 22, Theme.F(9.5f, FontStyle.Regular), Theme.Sub, info);
        lTTVal = L("", 120, 42, info.Width - 134, 22, Theme.F(10f, FontStyle.Bold), Theme.Text, info);
        lTTVal.TextAlign = ContentAlignment.MiddleRight;
        lRecent = L("", 14, 76, info.Width - 28, 22, Theme.F(8.5f, FontStyle.Regular), Theme.Sub, info);
        lRecent.AutoEllipsis = true;
        y += 112 + 12;

        // 지금 받기
        RoundButton bNow = Theme.Btn(T.S("collectNow"), true); bNow.SetBounds(Pad, y, Wd - Pad * 2, 40); Controls.Add(bNow);
        bNow.Click += (s, e) =>
        {
            if (eng.Busy) { MessageBox.Show(this, T.S("alreadyBusy"), T.S("app")); return; }
            eng.NowRequested = true;
        };
        y += 40 + 8;

        int bw = (Wd - Pad * 2 - 16) / 3;
        bPause = Theme.Btn(T.S("pause"), false); bPause.SetBounds(Pad, y, bw, 34); Controls.Add(bPause);
        bPause.Click += (s, e) => { eng.Paused = !eng.Paused; eng.Log(T.S(eng.Paused ? "logPaused" : "logResumed")); UpdateView(); };
        RoundButton bCal = Theme.Btn(T.S("calibrate"), false); bCal.SetBounds(Pad + bw + 8, y, bw, 34); Controls.Add(bCal);
        bCal.Click += (s, e) => new CalibForm(eng.Log).Show(this);
        RoundButton bTest = Theme.Btn(T.S("test"), false); bTest.SetBounds(Pad + (bw + 8) * 2, y, bw, 34); Controls.Add(bTest);
        bTest.Click += (s, e) => { if (RunTest != null) RunTest(); };
        y += 34 + 14;

        // 설정 카드
        Card set = new Card(); set.SetBounds(Pad, y, Wd - Pad * 2, 200); Controls.Add(set);
        L(T.S("settings"), 14, 10, 200, 20, Theme.F(8.5f, FontStyle.Bold), Theme.Sub, set);
        int sy = 38;
        nCheck = Num(set, T.S("checkMin"), sy, 1, 240, Settings.CheckSeconds / 60); sy += 36;
        nTT = Num(set, T.S("ttMin"), sy, 1, 240, Settings.TurntableSeconds / 60); sy += 36;
        nIdle = Num(set, T.S("idleSec"), sy, 10, 600, Settings.IdleSeconds); sy += 36;

        L(T.S("language"), 14, sy + 3, 165, 22, Font, Theme.Text, set);
        selLang = T.Lang;
        bEn = Theme.Btn("English", false); bKo = Theme.Btn("한국어", false);
        bEn.Font = Theme.F(9f, FontStyle.Regular); bKo.Font = new Font("맑은 고딕", 9f);
        bEn.SetBounds(set.Width - 14 - 150, sy, 74, 28); bKo.SetBounds(set.Width - 14 - 74, sy, 74, 28);
        set.Controls.Add(bEn); set.Controls.Add(bKo);
        bEn.Click += (s, e) => SetLang("en");
        bKo.Click += (s, e) => SetLang("ko");
        PaintLang();
        sy += 34;

        cTT = new CheckBox(); cTT.Text = T.S("ttEnable"); cTT.Checked = Settings.Turntable;
        cTT.ForeColor = Theme.Text; cTT.FlatStyle = FlatStyle.Flat; cTT.BackColor = Theme.Card;
        cTT.FlatAppearance.BorderColor = Theme.Sub; cTT.FlatAppearance.CheckedBackColor = Theme.Accent;
        cTT.FlatAppearance.MouseOverBackColor = Theme.Hover; cTT.Cursor = Cursors.Hand;
        cTT.SetBounds(14, sy + 2, 300, 28); set.Controls.Add(cTT);
        sy += 30;
        cFS = new CheckBox(); cFS.Text = T.S("fsEnable"); cFS.Checked = Settings.Fullscreen;
        cFS.ForeColor = Theme.Text; cFS.FlatStyle = FlatStyle.Flat; cFS.BackColor = Theme.Card;
        cFS.FlatAppearance.BorderColor = Theme.Sub; cFS.FlatAppearance.CheckedBackColor = Theme.Accent;
        cFS.FlatAppearance.MouseOverBackColor = Theme.Hover; cFS.Cursor = Cursors.Hand;
        cFS.SetBounds(14, sy + 2, set.Width - 28, 28); set.Controls.Add(cFS);
        sy += 30;
        cTray = new CheckBox(); cTray.Text = T.S("closeTray"); cTray.Checked = Settings.CloseToTray;
        cTray.ForeColor = Theme.Text; cTray.FlatStyle = FlatStyle.Flat; cTray.BackColor = Theme.Card;
        cTray.FlatAppearance.BorderColor = Theme.Sub; cTray.FlatAppearance.CheckedBackColor = Theme.Accent;
        cTray.FlatAppearance.MouseOverBackColor = Theme.Hover; cTray.Cursor = Cursors.Hand;
        cTray.SetBounds(14, sy + 2, set.Width - 28, 28); set.Controls.Add(cTray);
        set.Height = sy + 2 + 28 + 14;
        cTT.CheckedChanged += (s, e) => { nTT.Enabled = cTT.Checked; };
        nTT.Enabled = cTT.Checked;
        // 바꾸면 자동 저장 (연속으로 누르는 동안은 기다렸다가 한 번에)
        applyTimer = new System.Windows.Forms.Timer();
        applyTimer.Interval = 700;
        applyTimer.Tick += (s, e) => { applyTimer.Stop(); Apply(); };
        EventHandler changed = (s, e) => { applyTimer.Stop(); applyTimer.Start(); };
        nCheck.Changed += changed; nTT.Changed += changed; nIdle.Changed += changed;
        cTT.CheckedChanged += changed; cFS.CheckedChanged += changed; cTray.CheckedChanged += changed;
        y += set.Height + 12;

        // 하단
        int bw3 = (Wd - Pad * 2 - 16) / 3;
        RoundButton bFolder = Theme.Btn(T.S("folder"), false); bFolder.SetBounds(Pad, y, bw3, 32); Controls.Add(bFolder);
        bFolder.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + Settings.Dir + "\""); } catch { } };
        RoundButton bTray = Theme.Btn(T.S("toTray"), false); bTray.SetBounds(Pad + bw3 + 8, y, bw3, 32); Controls.Add(bTray);
        bTray.Click += (s, e) => Hide();
        RoundButton bExit = Theme.Btn(T.S("exit"), false); bExit.SetBounds(Pad + (bw3 + 8) * 2, y, bw3, 32); Controls.Add(bExit);
        bExit.Fill = Color.FromArgb(150, 52, 62); bExit.HoverFill = Color.FromArgb(196, 68, 78); bExit.DownFill = Color.FromArgb(120, 40, 50);
        bExit.Click += (s, e) => { ReallyClose = true; Close(); };
        y += 32 + Pad;

        ClientSize = new Size(Wd, y);
        // 화면 배율(125%, 150% 등)에 맞춰 크기 조정 - 글자는 이미 배율 반영됨
        float k;
        using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
        if (Math.Abs(k - 1f) > 0.01f) Scale(new SizeF(k, k));

        refresh = new System.Windows.Forms.Timer();
        refresh.Interval = 1000;
        refresh.Tick += (s, e) => UpdateView();
        refresh.Start();
        UpdateView();
    }

    Label L(string text, int x, int y, int w, int h, Font f, Color c, Control parent)
    {
        Label l = new Label();
        l.Text = text; l.SetBounds(x, y, w, h); l.Font = f; l.ForeColor = c;
        l.BackColor = parent.BackColor;
        l.TextAlign = ContentAlignment.MiddleLeft;
        parent.Controls.Add(l);
        return l;
    }

    Stepper Num(Control parent, string label, int y, int min, int max, int val)
    {
        L(label, 14, y + 3, 165, 22, Font, Theme.Text, parent);
        Stepper n = new Stepper(min, max, val);
        n.Font = Theme.F(10f, FontStyle.Bold);
        n.SetBounds(parent.Width - 14 - 150, y, 150, 28);
        parent.Controls.Add(n);
        return n;
    }

    // 언어는 누르면 바로 적용
    void SetLang(string lang)
    {
        if (lang == T.Lang) return;
        selLang = lang;
        T.Lang = lang;
        Settings.Save();
        if (LanguageChanged != null) LanguageChanged();
    }

    void PaintLang()
    {
        RoundButton on = selLang == "ko" ? bKo : bEn, off = selLang == "ko" ? bEn : bKo;
        on.Fill = Theme.Accent; on.HoverFill = Theme.AccentHover;
        off.Fill = Theme.Input; off.HoverFill = Theme.Hover;
        on.Invalidate(); off.Invalidate();
    }

    void Apply()
    {
        Settings.CheckSeconds = nCheck.Value * 60;
        Settings.TurntableSeconds = nTT.Value * 60;
        Settings.IdleSeconds = nIdle.Value;
        Settings.Turntable = cTT.Checked;
        Settings.Fullscreen = cFS.Checked;
        Settings.CloseToTray = cTray.Checked;
        Settings.Save();
        eng.ApplySettings();
        UpdateView();
    }

    public void UpdateView()
    {
        lState.Text = eng.StateText();
        Color c = Theme.Green;
        if (eng.Busy) c = Theme.Accent;
        else if (eng.Paused) c = Theme.Sub;
        else if (!eng.GameFound || !Settings.HasPanel()) c = Theme.Yellow;
        lDot.ForeColor = c;
        lDelVal.Text = eng.DeliveryText();
        lTTVal.Text = eng.TurntableText();
        lRecent.Text = T.S("recent") + ":  " + eng.RecentText();
        lRecent.ForeColor = eng.Warn != "" ? Theme.Yellow : Theme.Sub;
        bPause.Text = T.S(eng.Paused ? "resume" : "pause");
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // X 누르면 트레이로 숨김
        if (!ReallyClose && e.CloseReason == CloseReason.UserClosing && Settings.CloseToTray) { e.Cancel = true; Hide(); return; }
        refresh.Stop();
        if (applyTimer.Enabled) { applyTimer.Stop(); Apply(); }
        base.OnFormClosing(e);
    }
}

class TrayApp : ApplicationContext
{
    NotifyIcon ni;
    Engine eng = new Engine();
    Thread worker;
    SynchronizationContext sync;
    ToolStripMenuItem miStatus, miLast, miPause;
    MainForm form;
    bool rebuilding, exiting;

    public TrayApp()
    {
        if (SynchronizationContext.Current == null) SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        sync = SynchronizationContext.Current;
        Icon ic = null;
        try { ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        ni = new NotifyIcon();
        ni.Icon = ic ?? SystemIcons.Application;
        ni.Text = T.S("app");
        ni.Visible = true;
        ni.DoubleClick += (s, e) => ShowForm();

        BuildMenu();
        BuildForm(null);

        eng.OnWarn = w => sync.Post(_ => ni.ShowBalloonTip(5000, T.S("app"), w, ToolTipIcon.Warning), null);
        worker = new Thread(eng.Run);
        worker.IsBackground = true;
        worker.Start();

        form.Show();
        if (!Settings.HasPanel())
        {
            MessageBox.Show(form, T.S("firstRun"), T.S("app"));
            new CalibForm(eng.Log).Show(form);
        }
    }

    void BuildForm(Point? loc)
    {
        form = new MainForm(eng, ni.Icon);
        form.RunTest = RunTest;
        form.LanguageChanged = () => sync.Post(_ => RebuildForLanguage(), null);
        form.FormClosed += (s, e) => { if (!rebuilding) ExitApp(); };
        if (loc.HasValue) { form.StartPosition = FormStartPosition.Manual; form.Location = loc.Value; }
    }

    void RebuildForLanguage()
    {
        Point loc = form.Location;
        rebuilding = true;
        form.ReallyClose = true;
        form.Close();
        form.Dispose();
        rebuilding = false;
        BuildMenu();
        BuildForm(loc);
        ni.Text = T.S("app");
        form.Show();
    }

    void BuildMenu()
    {
        ContextMenuStrip m = new ContextMenuStrip();
        m.Items.Add(new ToolStripMenuItem(T.S("openWindow"), null, (s, e) => ShowForm()));
        m.Items.Add(new ToolStripSeparator());
        miStatus = new ToolStripMenuItem("-"); miStatus.Enabled = false; m.Items.Add(miStatus);
        miLast = new ToolStripMenuItem("-"); miLast.Enabled = false; m.Items.Add(miLast);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem(T.S("collectNow"), null, (s, e) =>
        {
            if (eng.Busy) { ni.ShowBalloonTip(2000, T.S("app"), T.S("alreadyBusy"), ToolTipIcon.Info); return; }
            eng.NowRequested = true;
        }));
        miPause = new ToolStripMenuItem(T.S("pause"), null, (s, e) => { eng.Paused = !eng.Paused; eng.Log(T.S(eng.Paused ? "logPaused" : "logResumed")); });
        m.Items.Add(miPause);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem(T.S("calibrate"), null, (s, e) => { CalibForm cf = new CalibForm(eng.Log); if (form.Visible) cf.Show(form); else cf.Show(); }));
        m.Items.Add(new ToolStripMenuItem(T.S("test"), null, (s, e) => RunTest()));
        m.Items.Add(new ToolStripMenuItem(T.S("folder"), null, (s, e) => { try { Process.Start("explorer.exe", "\"" + Settings.Dir + "\""); } catch { } }));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem(T.S("exit"), null, (s, e) => ExitApp()));
        m.Opening += (s, e) =>
        {
            miStatus.Text = eng.StateText() + "  |  " + T.S("delivery") + " " + eng.DeliveryText() +
                            (Settings.Turntable ? "  |  " + T.S("turntable") + " " + eng.TurntableText() : "");
            miLast.Text = T.S("recent") + ": " + eng.RecentText();
            miPause.Text = T.S(eng.Paused ? "resume" : "pause");
        };
        ContextMenuStrip old = ni.ContextMenuStrip;
        ni.ContextMenuStrip = m;
        if (old != null) old.Dispose();
    }

    void ShowForm()
    {
        form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    void RunTest()
    {
        if (eng.Busy) { MessageBox.Show(form, T.S("alreadyBusy"), T.S("app")); return; }
        IntPtr h = Game.Window();
        if (h == IntPtr.Zero) { MessageBox.Show(form, T.S("noGame"), T.S("app")); return; }
        try
        {
            string report = Game.UseWindow<string>(h, p =>
            {
                using (Bitmap bmp = Game.Capture(p))
                {
                    Frame f = new Frame(bmp);
                    bool green = Game.GaugeGreen(f);
                    PointF t = Game.TurntableXY();
                    using (Graphics g = Graphics.FromImage(bmp))
                    using (Pen red = new Pen(Color.Red, 3))
                    using (Pen lime = new Pen(Color.Lime, 3))
                    {
                        g.DrawRectangle(red, (int)(p.Width * Game.BoxX1), (int)(p.Height * Game.BoxY1),
                            (int)(p.Width * (Game.BoxX2 - Game.BoxX1)), (int)(p.Height * (Game.BoxY2 - Game.BoxY1)));
                        foreach (double fx in Game.GaugeSampleX)
                            g.DrawEllipse(red, (int)(p.Width * fx) - 5, (int)(p.Height * Game.GaugeY) - 5, 10, 10);
                        g.DrawRectangle(red, (int)(p.Width * Game.CntX1), (int)(p.Height * Game.CntY1),
                            (int)(p.Width * (Game.CntX2 - Game.CntX1)), (int)(p.Height * (Game.CntY2 - Game.CntY1)));
                        g.DrawEllipse(lime, (int)(p.Width * t.X) - 12, (int)(p.Height * t.Y) - 12, 24, 24);
                    }
                    bmp.Save(Settings.P("test_capture.png"), ImageFormat.Png);
                    return T.F("testResult", p.Width, p.Height, p.X, p.Y, green);
                }
            });
            MessageBox.Show(form, report, T.S("test"));
        }
        catch (Exception e) { MessageBox.Show(form, T.S("error") + e.Message, T.S("test")); }
    }

    void ExitApp()
    {
        if (exiting) return;
        exiting = true;
        eng.Quit = true;
        if (form != null && !form.IsDisposed) { form.ReallyClose = true; form.Close(); }
        ni.Visible = false;
        ni.Dispose();
        ExitThread();
    }
}

static class Program
{
    public const string Version = "2026.12.18";   // 업데이트할 때마다 날짜로 바꿈

    [STAThread]
    static void Main()
    {
        try { if (!W.SetProcessDpiAwarenessContext(new IntPtr(-4))) W.SetProcessDPIAware(); }
        catch { W.SetProcessDPIAware(); }

        Settings.Load();
        bool created;
        using (Mutex mtx = new Mutex(true, "MiniCozyAuto_Tray", out created))
        {
            if (!created) { MessageBox.Show(T.S("alreadyRun"), T.S("app")); return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
            {
                try { File.AppendAllText(Settings.P("minicozy.log"), "[error] " + e.Exception + "\r\n", Encoding.UTF8); } catch { }
                MessageBox.Show(T.S("error") + e.Exception.Message, T.S("app"));
            };
            Application.Run(new TrayApp());
        }
    }
}
