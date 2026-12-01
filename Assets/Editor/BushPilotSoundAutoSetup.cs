using BushPilot.Flight;
using BushPilot.Input;
using BushPilot.Missions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BushPilotSoundAutoSetup
{
    private const string AudioPath = "Assets/_Project/Audio/";

    [MenuItem("Tools/Bush Pilot/Connect 5 Event Sounds")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before connecting sound effects.", "OK");
            return;
        }

        AircraftController plane = Object.FindFirstObjectByType<AircraftController>();
        if (plane == null)
        {
            EditorUtility.DisplayDialog("Aircraft not found", "Open Mission01_TrainingValley and select the scene containing BushPlane_Player.", "OK");
            return;
        }

        AudioClip flaps = Load("flaps_motor");
        AudioClip checkpoint = Load("checkpoint_chime");
        AudioClip stall = Load("stall_warning");
        AudioClip touchdown = Load("touchdown");
        AudioClip crash = Load("crash");
        if (flaps == null || checkpoint == null || stall == null || touchdown == null || crash == null)
        {
            EditorUtility.DisplayDialog("Audio file missing", "One or more of the five .wav files were not found in " + AudioPath + "\nCheck filenames, then try again.", "OK");
            return;
        }

        BushPilotEventSounds component = plane.GetComponent<BushPilotEventSounds>();
        if (component == null) component = Undo.AddComponent<BushPilotEventSounds>(plane.gameObject);
        Undo.RecordObject(component, "Configure bush pilot event sounds");

        component.aircraft = plane;
        component.flightInput = plane.GetComponent<FlightInputAdapter>();
        component.landingDetector = plane.GetComponent<LandingDetector>();
        component.missionManager = Object.FindFirstObjectByType<MissionManager>();
        component.flapsMotor = flaps;
        component.checkpointChime = checkpoint;
        component.stallWarning = stall;
        component.touchdown = touchdown;
        component.crash = crash;

        EditorUtility.SetDirty(component);
        EditorSceneManager.MarkSceneDirty(plane.gameObject.scene);
        Selection.activeGameObject = plane.gameObject;
        EditorUtility.DisplayDialog("Sounds connected", "5 event sounds assigned to BushPlane_Player. Save scene (Ctrl+S), press Play, test V and the component's TEST commands.", "OK");
    }

    private static AudioClip Load(string filename)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath + filename + ".wav");
        if (clip == null) clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath + filename + ".ogg");
        return clip;
    }
}
