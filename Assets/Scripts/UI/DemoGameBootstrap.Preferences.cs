using System;
using UnityEngine;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private bool _preferenceWriteFailed;
        private string _preferenceWarning;

        private T ReadOptionalPreference<T>(Func<T> read, T fallback)
        {
            if (AutomatedRun) return fallback;
            try { return read(); }
            catch (Exception ex) { PreferenceFailure(ex); return fallback; }
        }

        // Only optional settings use this boundary. SaveService errors remain visible to the player.
        private bool WriteOptionalPreferences(Action write)
        {
            if (AutomatedRun || _preferenceWriteFailed) return false;
            return PersistOptionalPreference(write);
        }

        private bool PersistOptionalPreference(Action write)
        {
            try { write(); return true; }
            catch (Exception ex) { _preferenceWriteFailed = true; PreferenceFailure(ex); return false; }
        }

        private void PreferenceFailure(Exception ex)
        {
            _preferenceWarning = "设置暂时无法持久保存，本次游玩仍可使用。";
            Debug.LogWarning("[设置容错] " + ex.GetType().Name + "；继续使用当前设置，不阻断游戏初始化。");
        }
    }
}
