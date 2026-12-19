//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// What a <see cref="CircuitChipNode"/> is. The comments say what its <c>Children</c> hold.
/// </summary>
public enum CircuitChipNodeKind
{
	/// <summary>Statements, in order.</summary>
	Block,

	/// <summary>[condition, block] pairs (if, then each elseif), then the else block if any.</summary>
	If,

	/// <summary>[condition, block].</summary>
	While,

	/// <summary>[block, condition].</summary>
	DoWhile,

	/// <summary>Text = the loop variable; [start, end, step or null, block].</summary>
	For,

	/// <summary>Text = key variable, Text2 = value variable, TypeName = key type, TypeName2 = value type; [collection, block].</summary>
	Foreach,

	/// <summary>[subject, case…]; each case is a Case or Default node.</summary>
	Switch,

	/// <summary>[value, block of the statements after it].</summary>
	Case,

	/// <summary>[block of the statements after it].</summary>
	Default,

	/// <summary>No children.</summary>
	Break,

	/// <summary>No children.</summary>
	Continue,

	/// <summary>[value] or none.</summary>
	Return,

	/// <summary>[expression], run for its effect.</summary>
	Expression,

	/// <summary>Text = variable, Op = "=", "+=", …; [value].</summary>
	Assign,

	/// <summary>Text = variable; [value].</summary>
	Local,

	/// <summary>TypeName = element type; [collection, index, value].</summary>
	IndexAssign,

	/// <summary>Text = variable, Op = "++" or "--".</summary>
	Increment,

	/// <summary>Text = name, TypeName = return type, Params; [block].</summary>
	Function,

	/// <summary>Text = event name, Params; [block].</summary>
	Event,

	/// <summary>Text = include path.</summary>
	Include,

	/// <summary>Number = the value.</summary>
	Number,

	/// <summary>Text = the string.</summary>
	String,

	/// <summary>Text = variable name.</summary>
	Variable,

	/// <summary>Text = function name; [arguments…].</summary>
	Call,

	/// <summary>Text = method name; [receiver, arguments…].</summary>
	Method,

	/// <summary>Op = operator; [left, right].</summary>
	Binary,

	/// <summary>Op = "-", "!" or "+"; [operand].</summary>
	Unary,

	/// <summary>[condition, then, else].</summary>
	Ternary,

	/// <summary>A ?: B: [value, fallback].</summary>
	Fallback,

	/// <summary>TypeName = element type; [collection, index].</summary>
	Index,

	/// <summary>$X: Text = variable.</summary>
	Delta,

	/// <summary>~X: Text = input name.</summary>
	Triggered,

	/// <summary>->X: Text = port name.</summary>
	Wired,

	/// <summary>A function or event parameter: Text = name, TypeName = type.</summary>
	Parameter
}
