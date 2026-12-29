using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain;

namespace Laminar.Implementation.UnitTests;

public class ImplementationMockFactory
{
    private static IPersistentList CreatePersistentList(
        params IPersistentDataPoint[] dataPoints)
    {
        var list = Substitute.For<IPersistentList>();

        list.GetEnumerator()
            .Returns( _ => ((IEnumerable<IPersistentDataPoint>)dataPoints).GetEnumerator());

        ((IReadOnlyCollection<IPersistentDataPoint>)list)
            .Count.Returns(dataPoints.Length);

        for (var i = 0; i < dataPoints.Length; i++)
        {
            var index = i;
            list[index].Returns(dataPoints[index]);
        }

        return list;
    }
    
    internal static IPersistentDataPoint CreateDataPoint<T>(T value) where T : notnull
    {
        var point = Substitute.For<IPersistentDataPoint>();
        var persistentValue = Substitute.For<IPersistentValue<T>>();

        persistentValue.Value.Returns(value);
        point.GetValue<T>().Returns(new MayError<IPersistentValue<T>>(persistentValue));

        return point;
    }
}