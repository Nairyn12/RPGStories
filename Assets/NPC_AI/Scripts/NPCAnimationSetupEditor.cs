#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.RPG.NPC.Editor
{
    public static class NPCAnimationSetupEditor
    {
        private const string AnimationFolder = "Assets/NPC_AI/NPC_Models/Animations";
        private const string CharacterPath = "Assets/NPC_AI/NPC_Models/character (1).fbx";
        private const string ControllerPath = AnimationFolder + "/NPCAnimator.controller";
        private const string IdleClipPath = AnimationFolder + "/NPCIdle.anim";

        private static readonly (string FileName, string StateName)[] ImportedStates =
        {
            ("Paladin J Nordstrom@Drunk Walking Turn.fbx", "DrunkWalkingTurn"),
            ("Paladin J Nordstrom@Injured Walking.fbx", "InjuredWalking"),
            ("Paladin J Nordstrom@Iv Pole Walking.fbx", "PoleWalking"),
            ("Paladin J Nordstrom@Left Strafe Walking.fbx", "LeftStrafeWalking"),
            ("Paladin J Nordstrom@Lying Down.fbx", "LyingDown"),
            ("Paladin J Nordstrom@Right Strafe Walking.fbx", "RightStrafeWalking"),
            ("Paladin J Nordstrom@Running (1).fbx", "Running1"),
            ("Paladin J Nordstrom@Running (2).fbx", "Running2"),
            ("Paladin J Nordstrom@Running.fbx", "Running"),
            ("Paladin J Nordstrom@Start Walking.fbx", "StartWalking"),
            ("Paladin J Nordstrom@Stop Walking.fbx", "StopWalking"),
            ("Paladin J Nordstrom@Walking.fbx", "Walking"),
            ("Sit To Stand.fbx", "SitToStand"),
            ("Sitting (1).fbx", "Sitting1"),
            ("Sitting Idle (1).fbx", "SittingIdle1"),
            ("Sitting Idle (2).fbx", "SittingIdle2"),
            ("Sitting Idle.fbx", "SittingIdle"),
            ("Sitting Talking.fbx", "SittingTalking"),
            ("Sitting.fbx", "Sitting"),
            ("Stand To Sit.fbx", "StandToSit"),
            ("Talking (1).fbx", "Talking1"),
            ("Talking.fbx", "Talking"),
            ("Thoughtful Head Nod.fbx", "ThoughtfulHeadNod")
        };

        [MenuItem("Tools/NPC AI/Configure Animations and Controller")]
        public static void Configure()
        {
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null)
            {
                Debug.LogError($"[NPC AI] В {CharacterPath} не найден Humanoid Avatar.");
                return;
            }

            ConfigureAnimationImports(avatar);
            BuildController();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[NPC AI] Все Humanoid-клипы добавлены в NPCAnimator.controller.");
        }

        private static void ConfigureAnimationImports(Avatar avatar)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { AnimationFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
                    continue;

                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;

                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                foreach (ModelImporterClipAnimation clip in clips)
                    clip.loopTime = ShouldLoop(Path.GetFileNameWithoutExtension(path));
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static bool ShouldLoop(string fileName)
        {
            return fileName.Contains("Walking")
                || fileName.Contains("Running")
                || fileName.Contains("Sitting Idle");
        }

        private static void BuildController()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            stateMachine.states = Array.Empty<ChildAnimatorState>();
            stateMachine.stateMachines = Array.Empty<ChildAnimatorStateMachine>();
            stateMachine.anyStateTransitions = Array.Empty<AnimatorStateTransition>();
            stateMachine.entryTransitions = Array.Empty<AnimatorTransition>();

            AnimatorState idle = AddState(stateMachine, "NPCIdle", GetOrCreateIdleClip());
            stateMachine.defaultState = idle;

            foreach ((string fileName, string stateName) in ImportedStates)
                AddState(stateMachine, stateName, LoadClip(fileName));

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(stateMachine);
        }

        private static AnimatorState AddState(AnimatorStateMachine stateMachine, string name, Motion motion)
        {
            AnimatorState state = stateMachine.AddState(name);
            state.motion = motion;
            return state;
        }

        private static AnimationClip GetOrCreateIdleClip()
        {
            AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
            if (idle != null)
                return idle;

            idle = new AnimationClip { name = "NPCIdle" };
            AssetDatabase.CreateAsset(idle, IdleClipPath);
            return idle;
        }

        private static AnimationClip LoadClip(string fileName)
        {
            string path = $"{AnimationFolder}/{fileName}";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(candidate => !candidate.name.StartsWith("__preview__"));

            if (clip == null)
                Debug.LogWarning($"[NPC AI] В {path} не найден AnimationClip.");
            return clip;
        }
    }
}
#endif
