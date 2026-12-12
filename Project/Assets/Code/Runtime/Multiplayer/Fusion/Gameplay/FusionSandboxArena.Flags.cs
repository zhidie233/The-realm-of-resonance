using System;
using Fusion;
using Resonance.Domain.Anomaly;
using Resonance.Domain.Match;
using UnityEngine;
using MatchMode = Resonance.Foundation.GameMode;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [SerializeField] private float captureAreaRange = 3f;
        [SerializeField] private float[] flagReturnSeconds = { 5f, 5f };
        [SerializeField] private int flagCaptureScore;
        [SerializeField] private int flagRecoverScore;
        [SerializeField] private Transform[] flagVisuals = Array.Empty<Transform>();
        [SerializeField] private Vector3[] flagBases = Array.Empty<Vector3>();
        [SerializeField] private Quaternion[] flagHomeRotations = Array.Empty<Quaternion>();
        [SerializeField] private Collider[] flagTriggers = Array.Empty<Collider>();
        [SerializeField] private CarrierPose[] flagCarrierPoses = Array.Empty<CarrierPose>();

        [Serializable]
        private struct CarrierPose
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        public struct FlagState : INetworkStruct
        {
            public FlagLocation Location;
            public PlayerRef Carrier;
            public Vector3 Position;
            public TickTimer ReturnAt;
        }

        [Networked] public FlagState TeamOneFlag { get; private set; }
        [Networked] public FlagState TeamTwoFlag { get; private set; }

        internal Vector3 FlagBase(int team) => flagBases[team - 1];
        public Transform GetFlagVisual(int index) => flagVisuals[index];
        public bool LocalCarriesFlag(int index) =>
            (index == 0 ? TeamOneFlag : TeamTwoFlag).Carrier == Runner.LocalPlayer;

        private bool HasFlags => flagBases.Length == 2 && flagVisuals.Length == 2 &&
            flagTriggers.Length == 2 && flagCarrierPoses.Length == 2 && flagHomeRotations.Length == 2;

        private void ResetFlags()
        {
            if (!HasFlags) return;
            TeamOneFlag = Home(1);
            TeamTwoFlag = Home(2);
        }

        private FlagState Home(int team) => new FlagState
        {
            Location = FlagLocation.Home, Carrier = PlayerRef.None, Position = FlagBase(team)
        };

        private void DropCarriedFlag(PlayerRef player)
        {
            if (TeamOneFlag.Location == FlagLocation.Carried && TeamOneFlag.Carrier == player)
                TeamOneFlag = DropFlag(1, TeamOneFlag);
            if (TeamTwoFlag.Location == FlagLocation.Carried && TeamTwoFlag.Carrier == player)
                TeamTwoFlag = DropFlag(2, TeamTwoFlag);
        }

        private FlagState DropFlag(int team, FlagState flag)
        {
            flag.Location = FlagLocation.Dropped;
            flag.Carrier = PlayerRef.None;
            flag.ReturnAt = TickTimer.CreateFromSeconds(Runner, flagReturnSeconds[team - 1]);
            return flag;
        }

        private void UpdateFlags()
        {
            if (!HasFlags) return;
            var first = TeamOneFlag;
            var second = TeamTwoFlag;
            int scorer = 0;
            first = AdvanceFlag(1, first, second, ref scorer);
            second = AdvanceFlag(2, second, first, ref scorer);
            TeamOneFlag = first;
            TeamTwoFlag = second;

            if (scorer == 1) TeamOneScore++;
            if (scorer == 2) TeamTwoScore++;
            if (scorer != 0 && rules.ReachedGoal(Mathf.Max(TeamOneScore, TeamTwoScore))) FinishRound();
        }

        private FlagState AdvanceFlag(int team, FlagState flag, FlagState otherFlag, ref int scorer)
        {
            if (flag.Location == FlagLocation.Carried)
            {
                foreach (var previous in reconnecting.Values)
                    if (previous.PreviousPlayer == flag.Carrier) return flag;
                if (!TryGetActor(flag.Carrier, out var carrier) || carrier.Health <= 0)
                    return DropFlag(team, flag);

                flag.Position = GetFlagCarrierPose(carrier).position;
                bool inBase = (FlagBase(carrier.Team) - flag.Position).sqrMagnitude <= captureAreaRange * captureAreaRange;
                if (!CaptureFlagRules.CanCapture(otherFlag.Location, inBase)) return flag;

                scorer = carrier.Team;
                carrier.AddObjectiveScore(flagCaptureScore);
                ApplyResonance(ResonanceTrigger.FlagCapture);
                PublishNotice(MatchNotice.FlagCapture, carrier);
                return Home(team);
            }

            if (flag.Location == FlagLocation.Dropped && flag.ReturnAt.Expired(Runner)) return Home(team);

            foreach (var player in Runner.CommittedPlayers)
            {
                var trigger = flagTriggers[team - 1];
                if (!TryGetActor(player, out var actor) || actor.Health <= 0 ||
                    !Touches(trigger, flag.Position, flagHomeRotations[team - 1], actor))
                    continue;
                bool alreadyCarrying = otherFlag.Location == FlagLocation.Carried && otherFlag.Carrier == player;
                var action = CaptureFlagRules.Touch(flag.Location, actor.Team == team, alreadyCarrying);
                if (action == FlagInteraction.Return)
                {
                    actor.AddObjectiveScore(flagRecoverScore);
                    ApplyResonance(ResonanceTrigger.FlagRecover);
                    PublishNotice(MatchNotice.FlagPickup, actor, 3 - team);
                    return Home(team);
                }
                if (action == FlagInteraction.PickUp)
                {
                    flag.Location = FlagLocation.Carried;
                    flag.Carrier = player;
                    flag.Position = GetFlagCarrierPose(actor).position;
                    flag.ReturnAt = TickTimer.None;
                    ApplyResonance(ResonanceTrigger.FlagPickUp);
                    PublishNotice(MatchNotice.FlagPickup, actor, team);
                    return flag;
                }
            }
            return flag;
        }

        private void RenderFlags()
        {
            if (!HasFlags) return;
            bool show = Mode == MatchMode.CaptureMatch;
            RenderFlag(0, TeamOneFlag, show);
            RenderFlag(1, TeamTwoFlag, show);
        }

        private void RenderFlag(int index, FlagState state, bool show)
        {
            var visual = flagVisuals[index];
            if (visual.gameObject.activeSelf != show) visual.gameObject.SetActive(show);
            if (!show) return;
            visual.SetPositionAndRotation(state.Position, flagHomeRotations[index]);
            if (state.Location != FlagLocation.Carried || !TryGetActor(state.Carrier, out var actor)) return;
            var pose = GetFlagCarrierPose(actor);
            visual.SetPositionAndRotation(pose.position, pose.rotation);
        }

        private Pose GetFlagCarrierPose(FusionSandboxActor actor)
        {
            var anchor = flagCarrierPoses[actor.Team - 1];
            var position = actor.transform.TransformPoint(anchor.position) - Vector3.up * actor.BodyHalfHeight;
            return new Pose(position, actor.transform.rotation * anchor.rotation);
        }
    }
}
