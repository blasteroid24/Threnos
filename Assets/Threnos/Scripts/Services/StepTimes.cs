using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>Only for us: how long each step on the way into a room takes. On a phone nothing else can say which one was slow.</summary>
    internal sealed class StepTimes
    {
        private readonly Action<string> _note;

        /// <param name="note">Is told every step when it is over, also when it failed. Null when nobody wants to know.</param>
        public StepTimes(Action<string> note) => _note = note;

        public async Task<T> Take<T>(string step, Task<T> task)
        {
            var start = Time.realtimeSinceStartup;
            try
            {
                return await task;
            }
            finally
            {
                Note(step, start);
            }
        }

        public async Task Take(string step, Task task)
        {
            var start = Time.realtimeSinceStartup;
            try
            {
                await task;
            }
            finally
            {
                Note(step, start);
            }
        }

        private void Note(string step, float start) =>
            _note?.Invoke(FormattableString.Invariant($"{step}: {Time.realtimeSinceStartup - start:F1} s"));
    }
}
