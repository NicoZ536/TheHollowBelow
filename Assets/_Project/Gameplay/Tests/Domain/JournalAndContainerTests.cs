using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Items;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class JournalAndContainerTests
    {
        [Test]
        public void JournalCollectsOnceAndPersistsReadState()
        {
            var bus = new EventBus();
            using var rec = new EventRecorder<DocumentCollected>(bus);
            var journal = new DocumentJournal(bus);
            Assert.That(journal.Collect("doc.ward_memo_01"), Is.True);
            Assert.That(journal.Collect("doc.ward_memo_01"), Is.False);
            Assert.That(journal.Collect("Not Valid"), Is.False);
            journal.Collect("doc.lab_log_03");
            journal.MarkRead("doc.lab_log_03");
            Assert.That(rec.Events.Count, Is.EqualTo(2));

            var copy = new DocumentJournal(null);
            SaveRoundTrip.Copy(journal, copy);
            Assert.That(copy.Collected, Is.EqualTo(new[] { "doc.ward_memo_01", "doc.lab_log_03" }));
            Assert.That(copy.IsRead("doc.lab_log_03"), Is.True);
            Assert.That(copy.UnreadCount, Is.EqualTo(1));
        }

        [Test]
        public void KnowledgeUnlocksOnce()
        {
            var log = new KnowledgeLog(null);
            Assert.That(log.Unlock("info.lab_code_part1"), Is.True);
            Assert.That(log.Unlock("info.lab_code_part1"), Is.False);
            var copy = new KnowledgeLog(null);
            SaveRoundTrip.Copy(log, copy);
            Assert.That(copy.IsUnlocked("info.lab_code_part1"), Is.True);
        }

        [Test]
        public void SearchingKeepsWhatDoesNotFit()
        {
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            var inv = new Inventory(catalog, null, capacity: 1);
            var body = new SearchableContainerModel("body.guard_03", true, 1.5f);
            body.AddContent(ItemIds.Bandage, 1);
            body.AddContent(ItemIds.Battery, 2);
            body.AddContent(ItemIds.KeycardLevel2, 1);
            Assert.That(body.TryGetPrompt(out InteractionPrompt prompt) && prompt.HoldSeconds > 1f, Is.True);

            var taken = new List<string>();
            body.Search(inv, taken, out bool first);
            Assert.That(first, Is.True);
            Assert.That(inv.HasItem(ItemIds.KeycardLevel2), Is.True);
            Assert.That(body.RemainingStacks, Is.EqualTo(1), "one stack did not fit");
            Assert.That(body.TryGetPrompt(out prompt) && prompt.LabelKey == SearchableContainerModel.LabelTake, Is.True);

            var restored = new SearchableContainerModel("body.guard_03", true, 1.5f);
            SaveRoundTrip.Copy(body, restored);
            Assert.That(restored.HasBeenSearched, Is.True);
            Assert.That(restored.RemainingStacks, Is.EqualTo(1));
        }

        [Test]
        public void PickupIsBlockedWhenInventoryFull()
        {
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            var inv = new Inventory(catalog, null, capacity: 1);
            inv.TryAdd(ItemIds.Medkit);
            var pickup = new PickupModel(ItemIds.Fuse, 1);
            Assert.That(pickup.TryGetPrompt(inv, out InteractionPrompt p) && p.IsBlocked, Is.True);
            Assert.That(pickup.TryCollect(inv), Is.EqualTo(InteractionResult.Blocked));
            inv.TryRemove(ItemIds.Medkit);
            Assert.That(pickup.TryCollect(inv), Is.EqualTo(InteractionResult.Success));
            Assert.That(pickup.IsCollected, Is.True);
        }
    }
}
