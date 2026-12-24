using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>One record of a <see cref="ServerData"/> table.</summary>
public sealed class DataRecord
{
	internal DataRecord() { }

	public long Id { get; internal init; }
	public long OwnerSteamId { get; internal init; }
	public string Key { get; internal init; }
	public string Group { get; internal init; }
	public string Value { get; internal init; }
	public bool IsPublic { get; internal init; }
	public DateTimeOffset UpdatedAt { get; internal init; }

	internal string Table;
	internal Func<string, Task<DataRecord>> Change;
	internal Func<Task> Remove;
}

/// <summary>The answer to a call on one record. A refused or failed call has no Record and says why in Error.</summary>
public sealed class DataResult
{
	internal DataResult( DataRecord record, string error )
	{
		Record = record;
		Error = error;
	}

	public bool Ok => Error is null;
	public DataRecord Record { get; }
	public string Error { get; }
}

public sealed class DataPage
{
	internal DataPage( IReadOnlyList<DataRecord> records, long? next, string error )
	{
		Records = records;
		Next = next;
		Error = error;
	}

	public bool Ok => Error is null;
	public IReadOnlyList<DataRecord> Records { get; }

	/// <summary>Pass this as the cursor to get the following page. Null on the last one.</summary>
	public long? Next { get; }

	public string Error { get; }
}

/// <summary>
/// Records kept by s&amp;box's online database, so they follow the server owner between machines. Host only, and
/// the game must be published. Records belong to the Extender's package and the host's Steam account; each
/// addon's tables are "addon.table". A public record can be read by anyone playing the Extender: never store
/// private details of players in one. Treat every table as open to any addon. Call from the main thread.
/// </summary>
public static class ServerData
{
	public const int MaxValueBytes = 32 * 1024;
	public const int MaxKeyLength = 64;
	public const int MaxPageSize = 50;
	public const int WritesPerMinute = 30;
	public const int ReadsPerMinute = 60;

	// Replaceable so tests run without the backend.
	// Without a published game every call answers with the engine's own message.
	internal static Func<string, string, string, string, bool, Task<DataRecord>> CreateRecord = async ( table, key, value, group, isPublic ) =>
		Wrap( table, await Sandbox.Services.Database.GetTable( table ).Create( key, value, group, isPublic ) );

	internal static Func<string, long, Task<DataRecord>> GetRecord = async ( table, id ) =>
		Wrap( table, await Sandbox.Services.Database.GetTable( table ).Get( id ) );

	internal static Func<string, string, long, int, bool, Task<(DataRecord[] Records, long? Next)>> ListRecords = async ( table, group, cursor, pageSize, ownedOnly ) =>
	{
		var source = Sandbox.Services.Database.GetTable( table );
		var page = ownedOnly ? await source.ListOwned( group, cursor, pageSize ) : await source.List( group, cursor, pageSize );
		return (page.Records.Select( x => Wrap( table, x ) ).ToArray(), page.NextCursor);
	};

	public static Task<DataResult> Create( string addon, string table, string key, string value, string group = null, bool isPublic = false )
	{
		var name = TableName( addon, table );
		var error = CheckValue( value )
			?? (string.IsNullOrWhiteSpace( key ) || key.Length > MaxKeyLength ? $"A key is 1 to {MaxKeyLength} characters." : null)
			?? (group?.Length > MaxKeyLength ? $"A group is at most {MaxKeyLength} characters." : null)
			?? Gate( true, addon );

		return One( error, () => CreateRecord( name, key, value, group, isPublic ) );
	}

	public static Task<DataResult> Get( string addon, string table, long id )
	{
		var name = TableName( addon, table );
		return One( Gate( false, addon ), () => GetRecord( name, id ) );
	}

	/// <summary>A page of a table's records: those this host owns, or the public and own ones.</summary>
	public static async Task<DataPage> List( string addon, string table, string group = null, long cursor = 0, int pageSize = 20, bool ownedOnly = true )
	{
		var name = TableName( addon, table );
		var error = Gate( false, addon );
		if ( error is not null ) return new DataPage( Array.Empty<DataRecord>(), null, error );

		try
		{
			var (records, next) = await ListRecords( name, group, cursor, Math.Clamp( pageSize, 1, MaxPageSize ), ownedOnly );
			foreach ( var record in records ) record.Table = name;
			return new DataPage( records, next, null );
		}
		catch ( Exception e )
		{
			return new DataPage( Array.Empty<DataRecord>(), null, e.Message );
		}
	}

	/// <summary>Replace a record's value. It fails if the record changed since you read it: read it again.</summary>
	public static Task<DataResult> Update( string addon, DataRecord record, string value )
	{
		var error = CheckOwn( addon, record ) ?? CheckValue( value ) ?? Gate( true, addon );
		return One( error, () => record.Change( value ), record?.Table );
	}

	/// <summary>Delete a record. Returns null on success, otherwise the reason it was refused.</summary>
	public static async Task<string> Delete( string addon, DataRecord record )
	{
		var error = CheckOwn( addon, record ) ?? Gate( true, addon );
		if ( error is not null ) return error;

		try
		{
			await record.Remove();
			return null;
		}
		catch ( Exception e )
		{
			return e.Message;
		}
	}

	private static async Task<DataResult> One( string error, Func<Task<DataRecord>> call, string table = null )
	{
		if ( error is not null ) return new DataResult( null, error );

		try
		{
			var record = await call();
			record.Table ??= table;
			return new DataResult( record, null );
		}
		catch ( Exception e )
		{
			return new DataResult( null, e.Message );
		}
	}

	private static string TableName( string addon, string table )
	{
		ExtenderIds.RequireAddon( addon );
		ExtenderIds.RequireAddon( table );

		var name = $"{addon}.{table}";
		if ( name.Length > 64 ) throw new ArgumentException( $"'{name}' is longer than 64 characters." );
		return name;
	}

	private static string CheckOwn( string addon, DataRecord record )
	{
		ExtenderIds.RequireAddon( addon );
		return record?.Table?.StartsWith( addon + ".", StringComparison.Ordinal ) == true ? null : "That record is not one of this addon's.";
	}

	private static string CheckValue( string value ) =>
		value is null || System.Text.Encoding.UTF8.GetByteCount( value ) > MaxValueBytes ? $"A value is text of at most {MaxValueBytes / 1024} KB." : null;

	private static string Gate( bool write, string addon )
	{
		if ( !HostOptions.ServerData ) return ServiceGuard.Off;
		if ( !ServiceGuard.IsHost() ) return ServiceGuard.NotHost;

		var limit = write ? WritesPerMinute : ReadsPerMinute;
		return ServiceGuard.Limits.Take( write ? "data.write" : "data.read", addon, limit, limit * 4 ) ? null : ServiceGuard.TooFast;
	}

	private static DataRecord Wrap( string table, Sandbox.Services.Database.Record record ) => new()
	{
		Id = record.Id,
		OwnerSteamId = record.OwnerSteamId,
		Key = record.Key,
		Group = record.Group,
		Value = record.Value,
		IsPublic = record.IsPublic,
		UpdatedAt = record.UpdatedAt,
		Table = table,
		Change = async value => Wrap( table, await record.Update( value ) ),
		Remove = () => record.Delete()
	};
}
