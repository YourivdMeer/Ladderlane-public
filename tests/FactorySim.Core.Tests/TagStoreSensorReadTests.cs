using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 84: a never goal can watch a sensor tag too, so the simulation reads a sensor the way it reads an actuator.</summary>
public class TagStoreSensorReadTests
{
    private static TagStore Store() => new(new[]
    {
        new TagDefinition("Eye", TagDirection.Sensor),
        new TagDefinition("Belt", TagDirection.Actuator),
    });

    [Fact]
    public void A_sensor_reads_back_what_the_simulation_wrote_in_this_tick()
    {
        TagStore store = Store();

        Assert.False(store.GetSensor("Eye"));
        store.SetSensor("Eye", true);
        Assert.True(store.GetSensor("Eye"));
        store.ResetValues();
        Assert.False(store.GetSensor("Eye"));
    }

    [Fact]
    public void Reading_an_actuator_or_an_unknown_tag_as_a_sensor_is_an_error()
    {
        TagStore store = Store();

        Assert.ThrowsAny<Exception>(() => store.GetSensor("Belt"));
        Assert.ThrowsAny<Exception>(() => store.GetSensor("Nope"));
    }
}
