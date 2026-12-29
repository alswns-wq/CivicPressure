using System;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // "What's new" notice shown once in the main menu after the mod updates. The last version shown is kept in
    // CivicPressure.cgs; the DEV build keeps its own record so previewing it does not hide the Workshop notice.
    internal static class ReleaseNotes
    {
        // Must match the assembly version (Major.Minor.Build). Update the notes below with every release.
        internal const string Version = "0.6.9.4";
        private static SavedString seen;
        private static bool waiting;

        internal static string Title() { return Version + " " + L.T("업데이트 내역"); }

        // Read just before playing: keep it to about seven short lines. Details belong in the Workshop change notes.
        internal static string Body()
        {
            return "• " + L.T("폭동대가 바리케이드를 쌓아 경찰에 맞섭니다.") +
                "\n• " + L.T("시위와 폭동 행렬이 인도가 있는 다리를 건넙니다.") +
                "\n• " + L.T("학교·일자리 민원에 무엇이 부족한지 표시합니다.") +
                "\n• " + L.T("주민 건의서에도 ‘문제 장소 보기’ 버튼이 생겼습니다.") +
                "\n• " + L.T("해결한 지 1년이 넘은 문제는 새 민원으로 접수됩니다.") +
                "\n• " + L.T("폭동이 시작되지 않거나 끝나지 않던 문제를 고쳤습니다.") +
                "\n• " + L.T("소방서 근처를 소방 범위 밖으로 세던 문제를 고쳤습니다.") +
                "\n\n" + L.T("나머지는 Steam 창작마당 변경 내역에 있습니다.") +
                "\n" + L.T("AI를 활용한 모드입니다. 오류는 Steam 토론에 남겨 주세요.");
        }

        internal static bool ShouldShow(string lastShown, string current)
        {
            return !string.IsNullOrEmpty(current) && lastShown != current;
        }

        // Workshop build: once per version. DEV build: once per installed build, so each preview shows the notice.
        internal static string Stamp
        {
            get { return Edition.IsDev ? Version + "+" + typeof(ReleaseNotes).Assembly.ManifestModule.ModuleVersionId.ToString("N") : Version; }
        }

        internal static string SettingName { get { return Edition.IsDev ? "LastReleaseNotesDev" : "LastReleaseNotes"; } }

        internal static void OnEnabled()
        {
            try
            {
                if (UIView.GetAView() != null) Show();
                else if (!waiting) { LoadingManager.instance.m_introLoaded += Show; waiting = true; }
            }
            catch (Exception error) { Debug.LogWarning("[CivicPressure] Release notes skipped: " + error.Message); }
        }

        internal static void OnDisabled()
        {
            try { if (waiting) LoadingManager.instance.m_introLoaded -= Show; }
            catch { }
            waiting = false;
        }

        // The launcher's "Continue" starts the game with --continuelastsave and goes straight into the last city, so a
        // main-menu notice would vanish unseen (confirmed in output_log "Raw Command Line", 2026-09-17).
        internal static bool ContinueLaunch(string[] args)
        {
            if (args == null) return false;
            foreach (string arg in args)
                if (arg != null && string.Equals(arg.TrimStart('-'), "continuelastsave", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void Show()
        {
            OnDisabled();
            try
            {
                // Only in the main menu: enabling the mod inside a city waits for the next game start.
                if (Singleton<LoadingManager>.instance.m_loadingComplete) return;
                if (ContinueLaunch(Environment.GetCommandLineArgs()))
                {
                    Debug.Log("[CivicPressure] Launched with Continue: update notice deferred to the city.");
                    return;
                }
                Present();
            }
            catch (Exception error) { Debug.LogWarning("[CivicPressure] Release notes skipped: " + error.Message); }
        }

        // Once per update inside a city, for players who have not seen it in the main menu (mainly "Continue").
        internal static void OnCityLoaded()
        {
            try { Present(); }
            catch (Exception error) { Debug.LogWarning("[CivicPressure] Release notes skipped in city: " + error.Message); }
        }

        private static void Present()
        {
            LanguageSettings.Initialize();
            if (seen == null) seen = new SavedString(SettingName, "CivicPressure", "", true);
            if (!ShouldShow(seen.value, Stamp)) return;
            NoticePanel.Open(Title(), Body());
            seen.value = Stamp;
        }
    }
}
