using EECS.Core;
using EECS.Core.Components;
using EECS.Core.Events;

namespace EECS.Test_Core.Events;

[TestFixture]
public class EventsTests
{
    private enum EventOrder
    {
        Before,
        Main,
        After
    }

    private struct EventParameters
    {
        public int Value;
        public List<string> Calls;
        public List<World>? ReceivedWorlds;
    }

    private struct OrderedParameters
    {
        public List<string> Calls;
    }

    private World _world = null!;

    [SetUp]
    public void Setup()
    {
        _world = new World();
    }
    
    [Test]
    public void EntityCondition_WithWithoutAndPredicate_ShouldMatchExpectedEntities()
    {
        Entity withPosition = _world.Entities.Create();
        Entity withPositionAndVelocity = _world.Entities.Create();
        Entity withoutPosition = _world.Entities.Create();

        ComponentPool<Position> positions = _world.Components.GetSet<Position>();
        ComponentPool<Velocity> velocities = _world.Components.GetSet<Velocity>();
        positions.AddToEntity(withPosition);
        positions.AddToEntity(withPositionAndVelocity);
        velocities.AddToEntity(withPositionAndVelocity);

        EntityCondition condition = new(
            (world, entity) => entity == withPosition);
        condition.With<Position>().Without<Velocity>();

        Assert.Multiple(() =>
        {
            Assert.That(condition.Satisfied(_world, withPosition), Is.True);
            Assert.That(condition.Satisfied(_world, withPositionAndVelocity), Is.False);
            Assert.That(condition.Satisfied(_world, withoutPosition), Is.False);
        });
    }

    [Test]
    public void EntityEvent_EventAndHandlerFilters_ShouldOnlyInvokeMatchingHandlers()
    {
        Entity positionOnly = _world.Entities.Create();
        Entity positionAndVelocity = _world.Entities.Create();
        Entity velocityOnly = _world.Entities.Create();

        ComponentPool<Position> positions = _world.Components.GetSet<Position>();
        ComponentPool<Velocity> velocities = _world.Components.GetSet<Velocity>();
        positions.AddToEntity(positionOnly);
        positions.AddToEntity(positionAndVelocity);
        velocities.AddToEntity(positionAndVelocity);
        velocities.AddToEntity(velocityOnly);

        EntityEvent<EventOrder, EventParameters> entityEvent = new(
            new EntityCondition().With<Position>());
        entityEvent.RegisterHandler("AddOne", AddOne, EventOrder.Main);
        entityEvent.RegisterHandler("AddTen", AddTen, EventOrder.Main,
            filter: new EntityCondition().Without<Velocity>());

        EventParameters parameters = new() { Calls = [] };
        entityEvent.Fire(_world, positionOnly, ref parameters);
        Assert.That(parameters.Value, Is.EqualTo(11));

        parameters = new() { Calls = [] };
        entityEvent.Fire(_world, positionAndVelocity, ref parameters);
        Assert.That(parameters.Value, Is.EqualTo(1));

        parameters = new() { Calls = [] };
        entityEvent.Fire(_world, velocityOnly, ref parameters);
        Assert.That(parameters.Value, Is.EqualTo(0));
    }

    [Test]
    public void EntityEvent_ShouldRunHandlersByOrderAndSequenceAndPassRefParameters()
    {
        Entity entity = _world.Entities.Create();
        EntityEvent<EventOrder, EventParameters> entityEvent = new();
        entityEvent.RegisterHandler("AddOne", AddOneAndRecord, EventOrder.Main, sequence: 10);
        entityEvent.RegisterHandler("AddTen", AddTenAndRecord, EventOrder.Before);
        entityEvent.RegisterHandler("AddHundred", AddHundredAndRecord, EventOrder.Main, sequence: 0);

        EventParameters parameters = new() { Calls = [] };
        entityEvent.Fire(_world, entity, ref parameters);

        Assert.Multiple(() =>
        {
            Assert.That(parameters.Value, Is.EqualTo(111));
            Assert.That(parameters.Calls, Is.EqualTo(["ten", "hundred", "one"]));
        });
    }

    [Test]
    public void EntityEvent_SameEventFiredOnTwoWorlds_ShouldEvaluateFiltersAgainstPassedWorld()
    {
        World firstWorld = new();
        World secondWorld = new();
        Entity firstEntity = firstWorld.Entities.Create();
        Entity secondEntity = secondWorld.Entities.Create();

        firstWorld.Components.GetSet<Position>().AddToEntity(firstEntity);
        secondWorld.Components.GetSet<Position>().AddToEntity(secondEntity);
        secondWorld.Components.GetSet<Velocity>().AddToEntity(secondEntity);

        EntityEvent<EventOrder, EventParameters> entityEvent = new(
            new EntityCondition().With<Position>());
        entityEvent.RegisterHandler("AddOne", AddOne, EventOrder.Main,
            filter: new EntityCondition().Without<Velocity>());

        EventParameters firstParameters = new() { Calls = [] };
        entityEvent.Fire(firstWorld, firstEntity, ref firstParameters);
        EventParameters secondParameters = new() { Calls = [] };
        entityEvent.Fire(secondWorld, secondEntity, ref secondParameters);

        Assert.Multiple(() =>
        {
            Assert.That(firstParameters.Value, Is.EqualTo(1));
            Assert.That(secondParameters.Value, Is.EqualTo(0));
        });
    }

    [Test]
    public void EntityEvent_ConditionCheck_ShouldReceiveWorldPassedToFire()
    {
        World firstWorld = new();
        World secondWorld = new();
        Entity firstEntity = firstWorld.Entities.Create();
        Entity secondEntity = secondWorld.Entities.Create();

        List<World> receivedWorlds = [];
        EntityCondition condition = new((world, entity) =>
        {
            receivedWorlds.Add(world);
            return true;
        });
        EntityEvent<EventOrder, EventParameters> entityEvent = new(condition);

        EventParameters parameters = new() { Calls = [] };
        entityEvent.Fire(firstWorld, firstEntity, ref parameters);
        entityEvent.Fire(secondWorld, secondEntity, ref parameters);

        Assert.That(receivedWorlds, Is.EqualTo(new[] { firstWorld, secondWorld }));
    }

    [Test]
    public void EntityEvent_Handler_ShouldReceiveWorldPassedToFire()
    {
        World firstWorld = new();
        World secondWorld = new();
        Entity firstEntity = firstWorld.Entities.Create();
        Entity secondEntity = secondWorld.Entities.Create();

        EntityEvent<EventOrder, EventParameters> entityEvent = new();
        entityEvent.RegisterHandler("RecordWorld", RecordWorld, EventOrder.Main);

        EventParameters parameters = new() { ReceivedWorlds = [] };
        entityEvent.Fire(firstWorld, firstEntity, ref parameters);
        entityEvent.Fire(secondWorld, secondEntity, ref parameters);

        Assert.That(parameters.ReceivedWorlds, Is.EqualTo(new[] { firstWorld, secondWorld }));
    }

    [Test]
    public void EntityEvent_Fire_ShouldThrowWhenEntityDoesNotBelongToWorld()
    {
        World otherWorld = new();
        Entity foreignEntity = otherWorld.Entities.Create();

        EntityEvent<EventOrder, EventParameters> entityEvent = new();
        entityEvent.RegisterHandler("AddOne", AddOne, EventOrder.Main);

        EventParameters parameters = new() { Calls = [] };
        Assert.Throws<InvalidOperationException>(
            () => entityEvent.Fire(_world, foreignEntity, ref parameters));
    }

    [Test]
    public void EntityEvent_EventFilterSetAtConstruction_ShouldApplyAcrossWorlds()
    {
        World firstWorld = new();
        World secondWorld = new();
        Entity firstEntity = firstWorld.Entities.Create();
        Entity secondEntity = secondWorld.Entities.Create();

        firstWorld.Components.GetSet<Position>().AddToEntity(firstEntity);
        secondWorld.Components.GetSet<Position>().AddToEntity(secondEntity);
        secondWorld.Components.GetSet<Velocity>().AddToEntity(secondEntity);

        EntityEvent<EventOrder, EventParameters> entityEvent = new(
            new EntityCondition().With<Position>().Without<Velocity>());
        entityEvent.RegisterHandler("AddOne", AddOne, EventOrder.Main);

        EventParameters firstParameters = new() { Calls = [] };
        entityEvent.Fire(firstWorld, firstEntity, ref firstParameters);
        EventParameters secondParameters = new() { Calls = [] };
        entityEvent.Fire(secondWorld, secondEntity, ref secondParameters);

        Assert.Multiple(() =>
        {
            Assert.That(firstParameters.Value, Is.EqualTo(1));
            Assert.That(secondParameters.Value, Is.EqualTo(0));
        });
    }

    [Test]
    public void OrderedEvent_ShouldRunHandlersByOrderAndSequence()
    {
        OrderedEvent<EventOrder, OrderedParameters> orderedEvent = new();
        orderedEvent.RegisterHandler("RecordFirst", RecordFirst, EventOrder.After);
        orderedEvent.RegisterHandler("RecordSecond", RecordSecond, EventOrder.Before, 5);
        orderedEvent.RegisterHandler("RecordThird", RecordThird, EventOrder.Before, 0);

        OrderedParameters parameters = new() { Calls = [] };
        orderedEvent.Fire(ref parameters);

        Assert.That(parameters.Calls, Is.EqualTo(["third", "second", "first"]));
    }

    private static void AddOne(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.Value += 1;
    }

    private static void AddTen(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.Value += 10;
    }

    private static void AddOneAndRecord(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.Value += 1;
        parameters.Calls.Add("one");
    }

    private static void AddTenAndRecord(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.Value += 10;
        parameters.Calls.Add("ten");
    }

    private static void AddHundredAndRecord(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.Value += 100;
        parameters.Calls.Add("hundred");
    }

    private static void RecordWorld(World world, Entity entity, ref EventParameters parameters)
    {
        parameters.ReceivedWorlds!.Add(world);
    }

    private static void RecordFirst(ref OrderedParameters parameters)
    {
        parameters.Calls.Add("first");
    }

    private static void RecordSecond(ref OrderedParameters parameters)
    {
        parameters.Calls.Add("second");
    }

    private static void RecordThird(ref OrderedParameters parameters)
    {
        parameters.Calls.Add("third");
    }
}
