#if UNITY_EDITOR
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
            Debug.Log("[NPC AI] Humanoid-клипы и NPCAnimator.controller настроены.");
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
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Sit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stand", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Talk", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Sleep", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Activity", AnimatorControllerParameterType.Int);

            AnimationClip idle = GetOrCreateIdleClip();
            AnimationClip walk = LoadClip("Paladin J Nordstrom@Walking.fbx");
            AnimationClip run = LoadClip("Paladin J Nordstrom@Running.fbx");
            AnimationClip standToSit = LoadClip("Stand To Sit.fbx");
            AnimationClip sittingIdle = LoadClip("Sitting Idle.fbx");
            AnimationClip sitToStand = LoadClip("Sit To Stand.fbx");
            AnimationClip talking = LoadClip("Talking.fbx");
            AnimationClip sittingTalking = LoadClip("Sitting Talking.fbx");
            AnimationClip lyingDown = LoadClip("Paladin J Nordstrom@Lying Down.fbx");

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState locomotion = stateMachine.AddState("Locomotion");
            AnimatorState sitDown = AddState(stateMachine, "StandToSit", standToSit);
            AnimatorState sitting = AddState(stateMachine, "SittingIdle", sittingIdle);
            AnimatorState standUp = AddState(stateMachine, "SitToStand", sitToStand);
            AnimatorState talk = AddState(stateMachine, "Talking", talking);
            AnimatorState seatedTalk = AddState(stateMachine, "SittingTalking", sittingTalking);
            AnimatorState sleep = AddState(stateMachine, "Sleeping", lyingDown);
            stateMachine.defaultState = locomotion;

            BlendTree locomotionTree = new BlendTree
            {
                name = "Locomotion Blend Tree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotionTree, controller);
            locomotionTree.AddChild(idle, 0f);
            locomotionTree.AddChild(walk, 0.42f);
            locomotionTree.AddChild(run, 1f);
            locomotion.motion = locomotionTree;

            AddConditionTransition(locomotion, sitDown, "Sit", AnimatorConditionMode.If, false);
            AddExitTransition(sitDown, sitting);
            AddConditionTransition(sitting, standUp, "Stand", AnimatorConditionMode.If, false);
            AddExitTransition(standUp, locomotion);

            AnimatorStateTransition toTalk = stateMachine.AddAnyStateTransition(talk);
            ConfigureImmediateTransition(toTalk);
            toTalk.AddCondition(AnimatorConditionMode.If, 0f, "Talk");
            toTalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSitting");
            AddExitTransition(talk, locomotion);

            AnimatorStateTransition toSeatedTalk = stateMachine.AddAnyStateTransition(seatedTalk);
            ConfigureImmediateTransition(toSeatedTalk);
            toSeatedTalk.AddCondition(AnimatorConditionMode.If, 0f, "Talk");
            toSeatedTalk.AddCondition(AnimatorConditionMode.If, 0f, "IsSitting");
            AddExitTransition(seatedTalk, sitting);

            AnimatorStateTransition toSleep = stateMachine.AddAnyStateTransition(sleep);
            ConfigureImmediateTransition(toSleep);
            toSleep.AddCondition(AnimatorConditionMode.If, 0f, "Sleep");
            AddConditionTransition(sleep, locomotion, "Sleep", AnimatorConditionMode.IfNot, false);
        }

        private static AnimatorState AddState(AnimatorStateMachine stateMachine, string name, Motion motion)
        {
            AnimatorState state = stateMachine.AddState(name);
            state.motion = motion;
            return state;
        }

        private static void AddConditionTransition(
            AnimatorState from,
            AnimatorState to,
            string parameter,
            AnimatorConditionMode mode,
            bool hasExitTime)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = hasExitTime;
            transition.duration = 0.15f;
            transition.AddCondition(mode, 0f, parameter);
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 0.95f;
            transition.duration = 0.15f;
        }

        private static void ConfigureImmediateTransition(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.duration = 0.15f;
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
