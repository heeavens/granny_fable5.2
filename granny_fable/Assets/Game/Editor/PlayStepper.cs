using UnityEditor;
using UnityEngine;

namespace GlukhoyMys.EditorTools
{
    // Drives Play mode frame by frame from the editor tick. Used for unattended checks when the
    // desktop is locked and the player loop does not run on its own.
    public static class PlayStepper
    {
        static bool running;
        public static int Steps;

        [MenuItem("Glukhoy Mys/Debug/Start Stepper")]
        public static void Begin()
        {
            if (running) return;
            running = true;
            EditorApplication.isPaused = true;
            EditorApplication.update += Tick;
        }

        [MenuItem("Glukhoy Mys/Debug/Stop Stepper")]
        public static void End()
        {
            if (!running) return;
            running = false;
            EditorApplication.update -= Tick;
            EditorApplication.isPaused = false;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { End(); return; }
            EditorApplication.Step();
            Steps++;
        }
    }
}
