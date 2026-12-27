using System.Threading.Tasks;
using Threnos.Online;

namespace Threnos.Services
{
    /// <summary>A room that this device is in, and the line to the other one.</summary>
    public interface IOpenRoom
    {
        /// <summary>What the friend has to type.</summary>
        string Code { get; }

        bool IsCreator { get; }

        ILine Line { get; }

        /// <summary>Once in every rendered frame, before its ticks.</summary>
        void BeginFrame();

        /// <summary>Once in every rendered frame, after its ticks.</summary>
        void EndFrame();

        /// <summary>Goes away for good. Never fails: a room that nobody can reach any more ends by itself.</summary>
        Task CloseAsync();
    }
}
