using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Only for us: writes what went wrong into the file of the online matches. Unity would show it in red over the game, where it hides
    /// the screen and is gone when somebody asks for it.
    /// </summary>
    internal static class ErrorNotes
    {
        /// <summary>Something that goes wrong in every frame must not fill the phone.</summary>
        private const int MostNotes = 100;

        private static int _count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Debug.developerConsoleEnabled = false;
            if (!DevTools.AreOn || Application.isEditor) return;

            _count = 0;
            Application.logMessageReceived -= Write;
            Application.logMessageReceived += Write;
        }

        private static void Write(string words, string stack, LogType type)
        {
            if (type == LogType.Log || _count++ >= MostNotes) return;

            MatchReport.Write(type == LogType.Exception ? $"{type}: {words}{Environment.NewLine}{stack.TrimEnd()}" : $"{type}: {words}");
        }
    }
}
