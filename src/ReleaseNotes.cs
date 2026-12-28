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

        internal static string Body()
        {
            return "• " + L.T("약도에서 고속도로를 주황색으로 구분합니다.") +
                "\n• " + L.T("시위와 폭동 행렬이 인도가 있는 다리와 고가도로를 건넙니다. 다리 위에서 시작하거나 다리를 부수지는 않습니다.") +
                "\n• " + L.T("폭동대가 바리케이드를 쌓아 경찰에 맞섭니다. 경찰이 무장 지원을 요청한 때부터 쌓기 시작해 시간이 지날수록 견고해지고, 경찰이 충분히 모이면 무너집니다.") +
                "\n• " + L.T("구를 골라 ‘폭동 발생’을 눌러도 시작되지 않던 문제와, 경찰이 마지막 몇 명을 붙잡지 못해 폭동이 끝나지 않던 문제를 고쳤습니다.") +
                "\n• " + L.T("과잉 진압 민원이 저장한 도시를 불러오면 사라지던 문제를 고쳤습니다.") +
                "\n• " + L.T("학교 미배정 민원에 초등학교·고등학교·대학교 중 어디가 부족한지 표시합니다. 캠퍼스에 다니는 대학생과, 초등 과정을 마치지 못해 진학할 수 없는 청소년은 더 이상 미배정으로 세지 않습니다.") +
                "\n• " + L.T("일자리 민원에 학력별 구직자와 빈자리, 해결 방법을 표시합니다. 한 구의 고용 민원은 한 장으로 합치고, 직장을 잃은 지 얼마 안 된 사람은 세지 않으며, 맞는 자리가 충분하면 채용되는 동안 기한이 멈춥니다.") +
                "\n• " + L.T("재발 기준을 현실에 맞췄습니다. 해결한 지 달력으로 1년이 넘은 문제는 새 민원으로 접수되고, 오래된 재발은 불이익이 절반입니다.") +
                "\n• " + L.T("소방서를 짓거나 도로를 새로 놓은 뒤에도 소방 범위 밖으로 잘못 집계되던 문제를 고쳤습니다. 이제 경찰·의료와 같은 실시간 값을 봅니다.") +
                "\n• " + L.T("도시를 불러온 직후 학교·주거 민원과 시위가 저절로 해결된 것으로 처리되던 문제를 고쳤습니다.") +
                "\n• " + L.T("시설을 옮기거나 도로에 교차로를 내도 주민 반대가 사라지지 않습니다. 주민이 없는 구의 시설은 가까운 주거지 주민이 반대합니다.") +
                "\n• " + L.T("폭동대가 출동 중인 경찰차를 습격하던 문제, 시위 도로에 있던 차량이 사라지던 문제, 구청에서 시청으로 향하는 행렬이 갔던 길을 되돌아오던 문제를 고쳤습니다.") +
                "\n• " + L.T("시위나 폭동으로 막힌 도로를 출동 중인 소방차와 구급차가 지나가지 못하던 문제와, 빠른 배속에서 다친 경찰에게 구급차가 오지 않던 문제를 고쳤습니다.") +
                "\n• " + L.T("공원 정문이나 케이블카 정류장 옆 주택을 공원·대중교통이 없는 집으로 세던 문제를 고치고, 모드가 쓰는 메모리를 줄였습니다.") +
                "\n\n" + L.T("AI를 활용한 모드입니다. 오류는 Steam 토론에 남겨 주세요.");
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
