using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Raids and dungeons together on the main screen: they live on the Party screen (RaidView). The way in is in MainScreenController.Party.cs.</summary>
    public partial class MainScreenController
    {
        private RaidView raidView;
        private Raids boundRaids;
        private string raidGearStyle;
        private bool raidsDirty;
        private float raidsTimer;

        private void SetupRaids(VisualElement root)
        {
            var campView = root.Q("camp-view");
            if (campView == null) return;
            root.Q("raid-view")?.RemoveFromHierarchy();

            raidView = new RaidView(database) { TitleAfterName = TitleAfterName, ClassOf = PartyClassOf, InviteFriends = InviteToCamp, AskToGiveInUse = AskToGiveInUse, BringFriend = ShowCamp };
            raidView.ItemHovered += ShowEquipmentTooltip;
            raidView.ItemHoverEnded += HideEquipmentTooltip;
            campView.parent.Insert(campView.parent.IndexOf(campView) + 1, raidView.Element);
            if (Debug.isDebugBuild)
            {
                var test = new Button(() => { if (boundRaids != null) boundRaids.OpenForTesting = !boundRaids.OpenForTesting; }) { name = "party-raids-test", text = "Debug: raids any day" };
                test.AddToClassList("button");
                test.AddToClassList("party-header__debug");
                raidView.Element.Q(className: "party-header__side").Insert(0, test);
            }
            SetupPartyCalls();
        }

        private void BindRaids(GameSession session)
        {
            boundRaids = session.Raids;
            boundRaids.Changed += OnRaidsChanged;
            boundRaids.Opened += OnRaidsOpened;
            boundRaids.FightStarted += OnRaidFightStarted;
            boundRaids.FightEnded += OnRaidFightEnded;
            boundRaids.Told += OnRaidTold;
            raidView?.Bind(session);
            raidsDirty = true;
            RefreshTestParty();
        }

        private void UnbindRaids()
        {
            if (boundRaids == null) return;
            boundRaids.Changed -= OnRaidsChanged;
            boundRaids.Opened -= OnRaidsOpened;
            boundRaids.FightStarted -= OnRaidFightStarted;
            boundRaids.FightEnded -= OnRaidFightEnded;
            boundRaids.Told -= OnRaidTold;
            boundRaids = null;
            ForgetPartyCalls();
            if (raidView == null) return;
            raidView.Visible = false;
            raidView.Bind(null);
        }

        private void TickRaids(float deltaSeconds)
        {
            TickParty(deltaSeconds);
            raidsTimer -= deltaSeconds;
            if (boundRaids == null || (!raidsDirty && raidsTimer > 0f)) return;
            raidsTimer = boundRaids.IsFightOn ? .1f : 1f;
            raidsDirty = false;
            if (raidView == null || !raidView.Visible) return;
            FollowGearStyle(ref raidGearStyle, boundRaids.Style);
            raidView.Refresh();
        }

        private void OnRaidsChanged() => raidsDirty = true;
        private void OnRaidTold(string message) => ShowNotice(PlainNames(message)); // it may name another player

        private void OnRaidFightStarted()
        {
            ShowParty();
            PadToNewPage();
            if (boundRaids?.Fighter is { } fighter) SoundEffects.PlayBoss(fighter.Boss.Id, BossSound.Arrive);
            if (!string.IsNullOrEmpty(currentSession?.ActiveSkillId)) ShowNotice("Your other work waits until the fight is over", listed: false);
        }

        private void OnRaidsOpened()
        {
            const string message = "The weekend raids are open until Sunday night";
            // No news for someone who is far too new to join one.
            if (RaidFighter.Styles.Max(style => currentSession?.Skills.GetLevel(style) ?? 0) < RaidCatalog.GiantMinimumLevel) return;
            ShowNotice(message, listed: false);
            notifications.AddEvent(message, DateTime.Now);
        }

        private void OnRaidFightEnded(RaidResult result)
        {
            if (result.Won && !result.Left) SoundEffects.PlayBoss(result.Boss.Id, BossSound.Fall);
            string message = result.Boss.IsDungeon ? result.Won ? $"{result.Boss.Name} is cleared!" : $"Your group is out of {result.Boss.Name}"
                : result.Won ? $"{result.Boss.Name} is beaten!" : $"The fight with {result.Boss.Name} is over";
            notifications.AddEvent(message, DateTime.Now);
            if (raidView != null && raidView.Visible) PadToNewPage();
            // Someone who looked away in the meantime finds the result on the Party screen.
            if (raidView == null || !raidView.Visible) ShowNotice(message + ". Open Party to see the result", listed: false);
            QueueForecastRefresh();
        }
    }
}
