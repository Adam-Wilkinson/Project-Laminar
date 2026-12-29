using System.Reflection;

namespace Laminar.Contracts.Base;

public interface IAssemblyTypeScanner
{
    public Type[] GetTypes(Assembly assembly);
}