#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class VillageDialoguePlayModeTests
    {
        [UnityTest]
        public IEnumerator TalkingStopsTheInterlocutorAndTurnsThemTowardThePlayer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/NPC_AI_TEST.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var player = Object.FindFirstObjectByType<PlayerController>();
            var npc = GameObject.Find("NPC Alden").GetComponent<NPCInteractable>();
            var agent = npc.GetComponent<NavMeshAgent>();
            var animator = npc.GetComponent<Animator>();
            var other = GameObject.Find("NPC Bren").GetComponent<Animator>();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (agent.velocity.sqrMagnitude < 0.1f && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(agent.velocity.sqrMagnitude, Is.GreaterThanOrEqualTo(0.1f), "NPC did not start walking.");

            player.transform.position = npc.transform.position + npc.transform.right * 2f;
            npc.Interact(player.gameObject);
            Vector3 stoppedAt = npc.transform.position;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(DialogueUI.Instance.IsOpen, Is.True);
            Assert.That(player.enabled, Is.False);
            Assert.That(Vector3.Distance(stoppedAt, npc.transform.position), Is.LessThan(0.02f));
            var direction = Vector3.ProjectOnPlane(player.transform.position - npc.transform.position, Vector3.up).normalized;
            Assert.That(Vector3.Dot(npc.transform.forward, direction), Is.GreaterThan(0.98f));
            Assert.That(animator.speed, Is.GreaterThan(0f));
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("ThoughtfulHeadNod"), Is.True);
            Assert.That(other.speed, Is.GreaterThan(0f));

            DialogueRunner.Instance.EndDialogue();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(player.enabled, Is.True);
            Assert.That(animator.speed, Is.GreaterThan(0f));
            Assert.That(Vector3.Distance(stoppedAt, npc.transform.position), Is.GreaterThan(0.1f));
        }
    }
}
#endif
