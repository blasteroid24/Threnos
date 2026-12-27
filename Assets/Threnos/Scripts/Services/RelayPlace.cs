using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

namespace Threnos.Services
{
    /// <summary>A place that was reserved on one of Unity's relays, and the code that leads another device there.</summary>
    internal readonly struct RelayPlace
    {
        /// <summary>One friend. The other places are for the same friend, who may have to connect again before the relay has forgotten
        /// their old connection.</summary>
        private const int Guests = 3;

        private RelayPlace(RelayServerData data, string code)
        {
            Data = data;
            Code = code;
        }

        public RelayServerData Data { get; }
        public string Code { get; }

        /// <param name="region">Null lets Unity look for the nearest one, which takes some seconds.</param>
        public static async Task<RelayPlace> ReserveAsync(IRelayService relay, string region)
        {
            var allocation = await relay.CreateAllocationAsync(Guests, region);
            var code = await relay.GetJoinCodeAsync(allocation.AllocationId);
            return new RelayPlace(allocation.ToRelayServerData(RelayProtocol.Default), code);
        }

        public static async Task<RelayPlace> FindAsync(IRelayService relay, string code) =>
            new RelayPlace((await relay.JoinAllocationAsync(code)).ToRelayServerData(RelayProtocol.Default), code);
    }
}
