using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 44, step A0: a new go and its number must reach the simulation together.</summary>
public class TagStoreImageTests
{
    private static TagStore CreateStore() => new(new[]
    {
        new TagDefinition("Go", TagDirection.Actuator),
        new TagDefinition("Lamp", TagDirection.Actuator),
        new TagDefinition("Target", TagDirection.Actuator, TagKind.Int),
        new TagDefinition("Valve", TagDirection.Actuator, TagKind.Int, Unit: "%", Min: 0, Max: 100),
    });

    [Fact]
    public void The_image_sets_bits_and_numbers_in_one_go()
    {
        TagStore store = CreateStore();

        store.ApplyActuatorImage(new[] { true, false }, new[] { 7, 55 });
        store.EndTick();

        Assert.True(store.GetActuator("Go"));
        Assert.False(store.GetActuator("Lamp"));
        Assert.Equal(7, store.GetActuatorNumber("Target"));
        Assert.Equal(55, store.GetActuatorNumber("Valve"));
    }

    [Fact]
    public void The_image_clips_numbers_to_their_range_like_the_separate_call()
    {
        TagStore store = CreateStore();

        store.ApplyActuatorImage(new[] { false, false }, new[] { 20, 250 });
        store.EndTick();

        Assert.Equal(20, store.GetActuatorNumber("Target"));
        Assert.Equal(100, store.GetActuatorNumber("Valve"));
    }

    [Fact]
    public void A_forced_tag_stays_forced_when_an_image_arrives()
    {
        TagStore store = CreateStore();
        store.Force("Go", true);
        store.Force("Target", 9);

        store.ApplyActuatorImage(new[] { false, false }, new[] { 3, 0 });
        store.EndTick();

        Assert.True(store.GetActuator("Go"));
        Assert.Equal(9, store.GetActuatorNumber("Target"));
    }

    [Fact]
    public void The_image_must_match_the_number_of_tags()
    {
        TagStore store = CreateStore();

        Assert.Throws<ArgumentException>(() => store.ApplyActuatorImage(new[] { true }, new[] { 1, 2 }));
        Assert.Throws<ArgumentException>(() => store.ApplyActuatorImage(new[] { true, true }, new[] { 1 }));
    }

    /// <summary>
    /// The writer plays the link, the reader plays the main thread: one EndTick per loop, then the bit, then the number.
    /// Rounds alternate (go off, number 2n) and (go on, number 2n + 1); a go that is on must never come with the number of the round before.
    /// </summary>
    private static int CountMixedTicks(Action<TagStore, bool, int> write, int rounds)
    {
        TagStore store = CreateStore();
        int mixed = 0;
        bool done = false;
        var writer = new Thread(() =>
        {
            for (int n = 1; n <= rounds; n++)
            {
                write(store, false, n * 2);
                write(store, true, n * 2 + 1);
            }

            done = true;
        });
        writer.Start();
        while (!Volatile.Read(ref done))
        {
            store.EndTick();
            bool go = store.GetActuator("Go");
            int number = store.GetActuatorNumber("Target");
            if (go && number % 2 == 0)
            {
                mixed++;
            }
        }

        writer.Join();
        return mixed;
    }

    [Fact]
    public void A_go_that_is_on_never_comes_with_the_number_of_the_round_before()
    {
        int mixed = CountMixedTicks((store, go, number) => store.ApplyActuatorImage(new[] { go, false }, new[] { number, 0 }), 20000);

        Assert.Equal(0, mixed);
    }
}
