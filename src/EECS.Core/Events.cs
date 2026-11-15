using System.Collections.Specialized;
using System.Reflection.Metadata;
using EECS.Core.Components;

namespace EECS.Core.Events;

/// <summary>
/// Instance of this class describes a condition a entity might or might not satisfy.
/// </summary>
public class EntityCondition
{
    public readonly World OfWorld;
    public readonly ComponentsManager _components;
    private readonly List<int> _withTypes;
    private readonly List<int> _withoutTypes;

    private readonly List<IComponentPool> _withPools;
    private readonly List<IComponentPool> _withoutPools;

    public Predicate<Entity>? ConditionPredicate;

    public EntityCondition(World world, Predicate<Entity>? conditionPredicate = null)
    {
        OfWorld = world;
        _components = world.Components;
        
        _withTypes = new();
        _withoutTypes = new();
        
        _withPools = new();
        _withoutPools = new();

        ConditionPredicate = conditionPredicate;
    }

    public bool Satisfied(Entity entity)
    {
        for(int i = 0; i < _withTypes.Count; i++)
            if(!_withPools[i].EntityHasComponent(entity))
                return false;

        for(int i = 0; i < _withoutTypes.Count; i++)
            if(_withoutPools[i].EntityHasComponent(entity))
                return false;

        if(ConditionPredicate is null
        || ConditionPredicate(entity))
            return true;
        
        return false;
    }

    public EntityCondition With(Type componentType)
    {
        int compID = ComponentsManager.ComponentIDByType[componentType];
        _withTypes.Add(compID);
        _withPools.Add(_components.GetSet(compID));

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
        _withoutPools.Add(_components.GetSet(compID));

        return this;
    }

    public EntityCondition Without<T>()
    {
        return Without(typeof(T));
    }
}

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
    public delegate void EntityEventHandler(Entity entity, ref EventParam evParams);
    
    /// <summary>
    /// Usage _handlers[order][sequence], then foreach loop to ensure event execution order or use [sameSequenceEventName] to get a specific handler.
    /// </summary>
    private readonly SortedDictionary<int, SortedDictionary<string, Tuple<EntityCondition?, EntityEventHandler>>>[] _handlers;

    /// <summary>
    /// This is the condition an entity must satisfy in order for the EntityEvent to be fired upon it.
    /// This applies to all entities, to filter out entities per handler basis, use the filter parameter in <see cref="RegisterHandler"/>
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

    // O(1) now.
    public void RegisterHandler(string handlerName, EntityEventHandler handler, OrderEnum order, EntityCondition? filter = null, int sequence = 0)
    {
        int iorder = order.GetHashCode();
        if(!_handlers[iorder].ContainsKey(sequence))
            _handlers[iorder].Add(sequence, new SortedDictionary<string, Tuple<EntityCondition?, EntityEventHandler>>());
        _handlers[iorder][sequence].Add(handlerName, new Tuple<EntityCondition?, EntityEventHandler>(filter,handler));
    }

    public void Fire(Entity entity, ref EventParam evParams)
    {
        if(EventFilter != null && !EventFilter.Satisfied(entity))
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
                    && !filter.Satisfied(entity))
                        continue;
                    EntityEventHandler handler = filterHandlerTuple.Item2;
                    handler(entity, ref evParams);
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

