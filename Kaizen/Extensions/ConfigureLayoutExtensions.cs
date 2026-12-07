using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Binding;

namespace Kaizen.Extensions;

public static class ConfigureLayoutExtensions
{
    private static readonly HashSet<Type> Types = [];

    public static IServiceCollection AddReactiveView<T>(this IServiceCollection services)
        where T : class, IViewFor
        => services.AddReactiveView(typeof(T));

    private static IServiceCollection AddReactiveView(this IServiceCollection services, Type view)
    {
        if (Types.Contains(view))
            return services;

        var viewModelType = GetViewModelType(view);

        var viewForType = typeof(IViewFor<>).MakeGenericType(viewModelType!);

        services.AddTransient(viewForType, view);

        Types.Add(view);

        return services;
    }

    public static IServiceCollection AddReactivePage<T>(this IServiceCollection services)
    where T : class, IViewFor
        => services.AddReactivePage(typeof(T));

    private static IServiceCollection AddReactivePage(this IServiceCollection services, Type view)
    {
        if (Types.Contains(view))
            return services;

        var viewModelType = GetViewModelType(view);
        var attribute = view.GetCustomAttribute<ViewLayoutAttribute>();

        if (attribute?.LayoutType is { } layoutControl &&
            typeof(IViewFor).IsAssignableFrom(layoutControl))
        {
            services.AddReactiveViewLayout(layoutControl);
        }

        var viewForType = typeof(IViewFor<>).MakeGenericType(viewModelType!);

        services.AddTransient(viewForType, view);

        Types.Add(view);

        return services;
    }


    public static IServiceCollection AddReactiveViewLayout<T>(this IServiceCollection services)
         where T : ContentControl
     => services.AddReactiveViewLayout(typeof(T));

    public static IServiceCollection AddReactiveViewLayout(this IServiceCollection services, Type view)
    {
        if (Types.Contains(view))
            return services;

        if (!typeof(ContentControl).IsAssignableFrom(view))
            throw new InvalidOperationException("Type is not ContentControl");

        var viewModelType = GetViewModelType(view);

        if (viewModelType != null)
            services.AddTransient(viewModelType);

        services.AddReactiveView(view);

        return services;
    }

    private static Type? GetViewModelType(Type type)
    {
        if (typeof(ReactiveObject).IsAssignableFrom(type))
            return type;

        return type.GetInterfaces()
            .FirstOrDefault(x =>
                x.IsGenericType &&
                x.GetGenericTypeDefinition() == typeof(IViewFor<>))
            ?.GetGenericArguments()[0];
    }
}
