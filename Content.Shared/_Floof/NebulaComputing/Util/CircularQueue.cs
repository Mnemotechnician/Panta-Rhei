using System.Collections;
using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.Util;


/// <summary>
///     An array-based ring buffer with O(1) write and read operations and fixed capacity.
///     When the queue is full and a new element is added, the oldest element is overwritten.<br/><br/>
///
///     Useful for things like terminal outputs.
/// </summary>
/// <remarks>etSerializer doesn't support serializing generic classes. Use specific types instead (see below).</remarks>
/// <seealso cref="CharCircularQueue"/> <seealso cref="IntCircularQueue"/> <seealso cref="ObjectCircularQueue"/>
[Serializable, Virtual]
public class CircularQueue<T> : IEnumerable<T> where T : notnull
{
    private T[] _queue;
    private int _front;
    private int _rear;
    public int Capacity { get; private set; }
    public int Count { get; private set; }

    public CircularQueue(int size)
    {
        _queue = new T[size];
        _front = 0;
        _rear = -1;
        Capacity = size;
        Count = 0;
    }

    /// <summary>
    ///     Add an item to the end of the queue.
    /// </summary>
    public void Enqueue(T item)
    {
        _rear = (_rear + 1) % Capacity; // Circular increment
        _queue[_rear] = item;

        if (IsFull())
            _front = (_front + 1) % Capacity; // Move front as the oldest element is now overwritten
        else
            Count++;
    }

    /// <summary>
    ///     Remove an item from the beginning of the queue.
    /// </summary>
    public T Dequeue()
    {
        if (IsEmpty())
            throw new InvalidOperationException("Queue is empty");

        T item = _queue[_front];
        _front = (_front + 1) % Capacity; // Circular increment
        Count--;
        return item;
    }

    public T Peek()
    {
        if (IsEmpty())
            throw new InvalidOperationException("Queue is empty");
        return _queue[_front];
    }

    /// <summary>
    ///     Clears the queue, but does not clear the underlying array.
    ///     May lead to hanging references if called on a queue where <typeparamref name="T"/> is a reference type.
    /// </summary>
    public void ClearFast()
    {
        Count = 0;
        _front = 0;
        _rear = 0;
    }

    public bool IsEmpty() => Count == 0;

    public bool IsFull() => Count == Capacity;

    public IEnumerator<T> GetEnumerator()
    {
        var index = _front;
        for (var i = 0; i < Count; i++)
        {
            yield return _queue[index];
            index = (index + 1) % Capacity;
        }
    }

    public IEnumerator<T> GetEnumeratorReverse()
    {
        var index = _rear;
        for (var i = 0; i < Count; i++)
        {
            yield return _queue[index];

            index = (index - 1);
            if (index < 0)
                index = Capacity - 1;
        }
    }

    public T[] ToArray()
    {
        var array = new T[Count];
        int index = 0;
        foreach (var item in this)
            array[index++] = item;
        return array;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

[Serializable, NetSerializable]
public sealed class IntCircularQueue : CircularQueue<int>
{
    public IntCircularQueue(int size) : base(size) { }
}

[Serializable, NetSerializable]
public sealed class CharCircularQueue : CircularQueue<char>
{
    public CharCircularQueue(int size) : base(size) { }
}

[Serializable, NetSerializable]
public sealed class ObjectCircularQueue : CircularQueue<object>
{
    public ObjectCircularQueue(int size) : base(size) { }
}

public static class CircularQueueExtensions
{
    public static string AsString(this CircularQueue<char> queue) => new(queue.ToArray());

    public static void Append(this CircularQueue<char> queue, string str)
    {
        // This could probably be done better, but eh
        foreach (var c in str)
            queue.Enqueue(c);
    }
}
