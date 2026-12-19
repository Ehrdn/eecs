using System.Collections.Specialized;
using System.Reflection.Metadata;
using EECS.Core.Components;

namespace EECS.Core.Events;

/// <summary>
/// Instance of this class describes a condition an entity might or might not satisfy.
/// </summary>
public class EntityCondition
{
    private readonly List<int> _withTypes;
    private readonly List<int> _withoutTypes;

    /// <summary>
    /// Optional custom check evaluated along with the component conditions.
    /// It receives the world passed to <see cref="EntityEvent{TOrderEnum, TEventParam}.Fire"/> and the entity being checked.
    /// When null, the custom check passes.
    /// </summary>
    public EntityCheck? Check;

    public EntityCondition(EntityCheck? check = null)
    {
        _withTypes = new();
        _withoutTypes = new();

        Check = check;
    }

    public bool Satisfied(World world, Entity entity)
    {
        for(int i = 0; i < _withTypes.Count; i++)
            if(!world.Components.GetSet(_withTypes[i]).EntityHasComponent(entity))
                return false;

        for(int i = 0; i < _withoutTypes.Count; i++)
            if(world.Components.GetSet(_withoutTypes[i]).EntityHasComponent(entity))
                return false;

        if(Check is null
        || Check(world, entity))
            return true;
        
        return false;
    }

    public EntityCondition With(Type componentType)
    {
        int compID = ComponentsManager.ComponentIDByType[componentType];
        _withTypes.Add(compID);

        return this;
    }

    public EntityCondition With<T>()
    {
        return With(typeof(T));
    }
    
    public EntityCondition Without(Type componentType)
    {
        int compID = ComponentsManager.ComponentIDByType[componentType];
        _withoutTypes.Add(compID);

        return this;
    }

    public EntityCondition Without<T>()
    {
        return Without(typeof(T));
    }
}

/// <summary>
/// Custom check evaluated by an <see cref="EntityCondition"/>.
/// It receives the world passed to <see cref="EntityEvent{TOrderEnum, TEventParam}.Fire"/> along with the entity being checked.
/// </summary>
public delegate bool EntityCheck(World world, Entity entity);

/// <summary>
/// Events that are fired per entity basis.
/// Each instance of this class represents one kind of EntityEvent.
/// </summary>
/// <typeparam name="OrderEnum">A Enum Type of all the orders this event has. The enum type's underlying type must be int (the default). The handlers will be fired by the order of the Enum they're attached to.</typeparam>
/// <typeparam name="EventParam">A struct that will be passed down to handlers, where the previous handlers can modify this struct and pass it to later handlers.</typeparam>
public class EntityEvent<OrderEnum, EventParam>
    where OrderEnum : Enum
    where EventParam : struct
{
    public readonly int OrderCount;
    public delegate void EntityEventHandler(World world, Entity entity, ref EventParam evParams);
    
    /// <summary>
    /// Usage _handlers[order][sequence], then foreach loop to ensure event execution order or use [sameSequenceEventName] to get a specific handler.
    /// </summary>
    private readonly SortedDictionary<int, SortedDictionary<string, Tuple<EntityCondition?, EntityEventHandler>>>[] _handlers;

    /// <summary>
    /// This is the condition an entity must satisfy in order for the EntityEvent to be fired upon it.
    /// This applies to all entities and is evaluated against the world passed to <see cref="Fire"/>. To filter out entities per handler basis, use the filter parameter in <see cref="RegisterHandler"/>
    /// </summary>
    public EntityCondition? EventFilter;

    public EntityEvent(EntityCondition? eventFilter = null)
    {
        OrderCount = Enum.GetNames(typeof(OrderEnum)).Length;
        _handlers = new SortedDictionary<int, SortedDictionary<string, Tuple<EntityCondition?, EntityEventHandler>>>[OrderCount];
        for(int i = 0; i < OrderCount; i++)
            _handlers[i] = new();
        EventFilter = eventFilter;
    }

    /// <summary>
    /// Registers a handler to this event.
    /// </summary>
    /// <param name="handlerName">Name of the handler. Affects order of execution if multiple handlers are registered at the same order and sequence.</param>
    /// <param name="handler">Use <see cref="EntityEventHandler"/> to register.</param>
    /// <param name="order">The order in which the handler should be executed.</param>
    /// <param name="filter">An optional condition that must be satisfied for the handler to be executed.</param>
    /// <param name="sequence">The sequence within the order in which the handler should be executed.</param>
    public void RegisterHandler(string handlerName, EntityEventHandler handler, OrderEnum order, EntityCondition? filter = null, int sequence = 0)
    {
        int iorder = order.GetHashCode();
        if(!_handlers[iorder].ContainsKey(sequence))
            _handlers[iorder].Add(sequence, new SortedDictionary<string, Tuple<EntityCondition?, EntityEventHandler>>());
        _handlers[iorder][sequence].Add(handlerName, new Tuple<EntityCondition?, EntityEventHandler>(filter,handler));
    }

    public void Fire(World world, Entity entity, ref EventParam evParams)
    {
        if(!world.Entities.IsAlive(entity))
            throw new InvalidOperationException($"{entity} does not belong to world {world.ID}.");

        if(EventFilter != null && !EventFilter.Satisfied(world, entity))
            return;
        for(int order = 0; order < _handlers.Length; order++)
        {
            foreach(var kv in _handlers[order])
            {
                foreach(var filterHandlerKv in kv.Value)
                {
                    var filterHandlerTuple = filterHandlerKv.Value;
                    EntityCondition? filter = filterHandlerTuple.Item1;
                    if(filter != null
                    && !filter.Satisfied(world, entity))
                        continue;
                    EntityEventHandler handler = filterHandlerTuple.Item2;
                    handler(world, entity, ref evParams);
                }
            }
        }
    }
}

public class OrderedEvent<OrderEnum, EventParam>
    where OrderEnum : Enum
    where EventParam : struct
{
    public readonly int OrderCount;
    public delegate void OrderedEventHandler(ref EventParam evParams);
    
    /// <summary>
    /// Usage: _handlers[order][sequence][sameSequenceEventIndex]
    /// </summary>
    private readonly SortedDictionary<int, SortedDictionary<string, OrderedEventHandler>>[] _handlers;

    public OrderedEvent()
    {
        OrderCount = Enum.GetNames(typeof(OrderEnum)).Length;
        _handlers = new SortedDictionary<int, SortedDictionary<string, OrderedEventHandler>>[OrderCount];
        for(int i = 0; i < OrderCount; i++)
            _handlers[i] = new();
    }

    // O(1).
    public void RegisterHandler(string handlerName, OrderedEventHandler handler, OrderEnum order, int sequence = 0)
    {
        int iorder = order.GetHashCode();
        if(!_handlers[iorder].ContainsKey(sequence))
            _handlers[iorder].Add(sequence, new SortedDictionary<string, OrderedEventHandler>());
        _handlers[iorder][sequence].Add(handlerName, handler);
    }

    public void Fire(ref EventParam evParams)
    {
        for(int order = 0; order < _handlers.Length; order++)
        {
            foreach(var kv in _handlers[order])
            {
                foreach(var handlerKv in kv.Value)
                    handlerKv.Value(ref evParams);
            }
        }
    }
}

