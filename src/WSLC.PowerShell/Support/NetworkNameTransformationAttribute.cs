using System;
using System.Linq;
using System.Management.Automation;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

/// <summary>
/// Lets a parameter that takes network names also take the objects Get-ContainerNet writes,
/// which PowerShell would otherwise turn into their type name.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class NetworkNameTransformationAttribute : ArgumentTransformationAttribute
{
    public override object Transform(EngineIntrinsics engineIntrinsics, object inputData)
    {
        return Unwrap(inputData) switch
        {
            object[] items => items.Select(NameOf).ToArray(),
            var item => NameOf(item)
        };
    }

    private static object NameOf(object item)
    {
        return Unwrap(item) is NetworkInfo network ? network.Name : item;
    }

    private static object Unwrap(object item)
    {
        return item is PSObject wrapper ? wrapper.BaseObject : item;
    }
}
