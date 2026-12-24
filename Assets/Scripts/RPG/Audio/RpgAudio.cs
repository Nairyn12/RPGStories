using System;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Static bridge between core RPG scripts (Game.RPG assembly) and the scene audio director
    /// (TestIslandAudioManager, default assembly). All calls are null-safe and no-op when no
    /// director is registered.
    /// </summary>
    public static class RpgAudio
    {
        public static Action<Vector3> Pickup;
        public static Action<Vector3, float> Hit;
        public static Action<Vector3> Swing;
        public static Action<Vector3> Death;
        public static Action DialogueOpen;
        public static Action DialogueBlip;
        public static Action<Vector3> ChestOpen;
        public static Action<Vector3> Barrier;
        public static Action<Vector3> WorldInteract;

        public static void PlayPickup(Vector3 position) => Pickup?.Invoke(position);
        public static void PlayHit(Vector3 position, float strength = 1f) => Hit?.Invoke(position, strength);
        public static void PlaySwing(Vector3 position) => Swing?.Invoke(position);
        public static void PlayDeath(Vector3 position) => Death?.Invoke(position);
        public static void PlayDialogueOpen() => DialogueOpen?.Invoke();
        public static void PlayDialogueBlip() => DialogueBlip?.Invoke();
        public static void PlayChestOpen(Vector3 position) => ChestOpen?.Invoke(position);
        public static void PlayBarrier(Vector3 position) => Barrier?.Invoke(position);
        public static void PlayWorldInteract(Vector3 position) => WorldInteract?.Invoke(position);

        public static void ResetHandlers()
        {
            Pickup = null;
            Hit = null;
            Swing = null;
            Death = null;
            DialogueOpen = null;
            DialogueBlip = null;
            ChestOpen = null;
            Barrier = null;
            WorldInteract = null;
        }
    }
}
