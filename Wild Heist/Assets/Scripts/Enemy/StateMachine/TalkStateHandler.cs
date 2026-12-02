using Unity.Netcode;
using UnityEngine;

public class TalkStateHandler : IEnemyStateHandler
{
    private ulong talkerClientId;
    private float elapsed;
    private bool restoreAgentRotation;

    public void Enter(Enemy enemy, object context)
    {
        if (enemy.Dialogue == null || context is not ulong clientId)
        {
            Debug.LogError($"[{nameof(TalkStateHandler)}] '{enemy.name}' entered Talk without {nameof(NpcDialogue)} or talker client id.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
            return;
        }

        talkerClientId = clientId;
        elapsed = 0f;

        enemy.Patrol.StopPatrol();
        enemy.Movement.StopMoving();

        restoreAgentRotation = enemy.Agent != null && enemy.Agent.enabled && enemy.Agent.updateRotation;
        if (restoreAgentRotation)
            enemy.Agent.updateRotation = false;

        enemy.Dialogue.ServerSetTalker(clientId);
    }

    public void Tick(Enemy enemy)
    {
        NpcDialogue dialogue = enemy.Dialogue;
        elapsed += Time.deltaTime;

        if (!TryGetTalkerTransform(out Transform talker))
        {
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
            return;
        }

        Vector3 toTalker = talker.position - enemy.transform.position;
        toTalker.y = 0f;

        enemy.Detection?.SetDialogueReach(toTalker.magnitude);

        if (enemy.Detection != null
            && enemy.Detection.TryDetectPlayer(out ulong detectedId, out _, PlayerDetectionFilter.Standard, talkerClientId)
            && EnemyReaction.TryBeginSpotting(enemy, detectedId, PlayerDetectionFilter.Standard))
            return;

        if (toTalker.sqrMagnitude > dialogue.MaxTalkDistance * dialogue.MaxTalkDistance || elapsed >= dialogue.MaxTalkDuration)
        {
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
            return;
        }

        dialogue.ServerTickSession(Time.deltaTime);

        if (enemy.CurrentState != EnemyState.Talk)
            return;

        if (toTalker.sqrMagnitude < 0.0001f)
            return;

        Quaternion target = Quaternion.LookRotation(toTalker.normalized, Vector3.up);
        enemy.transform.rotation = Quaternion.RotateTowards(enemy.transform.rotation, target, dialogue.TurnSpeed * Time.deltaTime);
    }

    public void Exit(Enemy enemy)
    {
        if (restoreAgentRotation && enemy.Agent != null)
            enemy.Agent.updateRotation = true;

        restoreAgentRotation = false;
        enemy.Dialogue?.ServerClearTalker();
        enemy.Detection?.ReleaseRadiusRestore();
    }

    private bool TryGetTalkerTransform(out Transform talker)
    {
        talker = null;

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.ConnectedClients.TryGetValue(talkerClientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
            return false;

        talker = client.PlayerObject.transform;
        return true;
    }
}
