using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Reads what was saved as JSON, on the device or online.</summary>
    internal static class SavedText
    {
        /// <returns>Null when there is nothing, or nothing that can be read. The game has to start with a damaged text too.</returns>
        public static T Read<T>(string text) where T : class
        {
            if (string.IsNullOrEmpty(text)) return null;

            try
            {
                return JsonUtility.FromJson<T>(text);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"A saved {typeof(T).Name} is damaged and is left out: {exception.Message}");
                return null;
            }
        }
    }
}
