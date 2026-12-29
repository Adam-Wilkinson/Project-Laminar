using System.Reflection;
using Laminar.Contracts.Base;

namespace Laminar.Implementation.Base;

public class AssemblyTypeScanner : IAssemblyTypeScanner
{
    public Type[] GetTypes(Assembly assembly) => assembly.GetTypes();
}