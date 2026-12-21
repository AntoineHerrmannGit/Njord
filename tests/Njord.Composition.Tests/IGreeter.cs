namespace Njord.Composition.Tests;

/// <summary>A port with several services, told apart by language.</summary>
internal interface IGreeter : IKeyedService<string>;
