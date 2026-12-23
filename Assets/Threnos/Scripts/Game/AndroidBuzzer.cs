#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Android's vibrator. It is called through the raw interface with everything looked up ahead, because the convenient one
    /// allocates memory on each call.
    /// </summary>
    internal sealed class AndroidBuzzer : IBuzzer
    {
        private readonly AndroidJavaObject _vibrator;
        private readonly AndroidJavaClass _effects;
        private readonly AndroidJavaObject[] _prepared;
        private readonly jvalue[] _argument = new jvalue[1];
        private readonly IntPtr _vibrate;

        private AndroidBuzzer(AndroidJavaObject vibrator, int slots)
        {
            _vibrator = vibrator;
            _effects = new AndroidJavaClass("android.os.VibrationEffect");
            _prepared = new AndroidJavaObject[slots];
            _vibrate = AndroidJNI.GetMethodID(
                vibrator.GetRawClass(), "vibrate", "(Landroid/os/VibrationEffect;)V");
        }

        /// <returns>Null on a device without a motor.</returns>
        public static AndroidBuzzer TryCreate(int slots)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (vibrator != null && vibrator.Call<bool>("hasVibrator")) return new AndroidBuzzer(vibrator, slots);

            vibrator?.Dispose();
            return null;
        }

        public void Prepare(int slot, int milliseconds, int amplitude) =>
            _prepared[slot] = _effects.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, amplitude);

        public void Play(int slot)
        {
            _argument[0].l = _prepared[slot].GetRawObject();
            AndroidJNI.CallVoidMethod(_vibrator.GetRawObject(), _vibrate, _argument);
        }

        public void Dispose()
        {
            foreach (var effect in _prepared) effect?.Dispose();
            _effects.Dispose();
            _vibrator.Dispose();
        }
    }
}
#endif
