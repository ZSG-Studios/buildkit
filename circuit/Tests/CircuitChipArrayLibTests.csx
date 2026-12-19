/// <summary>
/// The array and table libraries: typed push/pop/get/set/insert/remove, count, exists, clone,
/// add, reverse, concat, sum/min/max, table keys and typed slots, and the limits: the item cap,
/// tables can't hold themselves or nest too deep, and copies are independent.
/// </summary>
public static class CircuitChipArrayLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			check.Equal( 3.0, rig.Num( "array(1, \"a\", vec()):count()" ), "array(...) holds mixed values" );
			check.Equal( 3.0, rig.NumOf( "A = array(1, 2)\nA:pushNumber(3)\nR = A:count()" ), "pushNumber" );
			check.Equal( 2.0, rig.NumOf( "A = array(1, 2)\nR = A:popNumber()" ), "popNumber" );
			check.Equal( 0.0, rig.NumOf( "A = array()\nR = A:popNumber()" ), "popping empty gives the default" );
			check.Equal( 20.0, rig.Num( "array(10, 20):number(2)" ), "number(i)" );
			check.Equal( 0.0, rig.Num( "array(\"x\"):number(1)" ), "a slot of another type reads as the default" );
			check.Equal( 5.0, rig.NumOf( "A = array(1, 2)\nA:setNumber(2, 5)\nR = A[2, number]" ), "setNumber" );
			check.Equal( 9.0, rig.NumOf( "A = array(1, 2)\nA:insertNumber(1, 9)\nR = A[1, number] * (A:count() == 3)" ), "insertNumber" );
			check.Equal( 1.0, rig.NumOf( "A = array(1, 2)\nR = A:removeNumber(1) * (A:count() == 1)" ), "removeNumber" );
			check.Equal( "b", rig.StrOf( "A = array()\nA:pushString(\"a\")\nA:pushString(\"b\")\nR = A:popString() + A:string(2)" ), "string push/pop" );
			check.Equal( "ab", rig.StrOf( "A = array(\"b\")\nA:insertString(1, \"a\")\nA:setString(3, \"x\")\nR = A:removeString(1) + A:string(1)" ), "string insert/set/remove" );
			check.Near( new Vector3( 1, 2, 3 ), rig.VecOf( "A = array()\nA:pushVector(vec(1, 2, 3))\nA:setVector(2, vec(4))\nA:insertVector(1, vec(7))\nA:removeVector(1)\nR = A:vector(1) + A:popVector() - vec(4)" ), 0.001f, "vector slots" );
			check.Equal( 5.0, rig.NumOf( "A = array()\nA:pushAngle(ang(1, 2, 3))\nA:setAngle(2, ang(4))\nA:insertAngle(1, ang(9))\nA:removeAngle(1)\nR = A:angle(1):yaw() + A:popAngle():yaw() - 1" ), "angle slots" );
			check.Equal( 1.0, rig.NumOf( "A = array()\nA:pushEntity(entity())\nA:setEntity(2, entity())\nA:insertEntity(1, noentity())\nA:removeEntity(1)\nR = (A:entity(1) == entity()) & (A:popEntity() == entity())" ), "entity slots" );
			check.Equal( 1.0, rig.Num( "array(1, 2):exists(2)" ), "exists" );
			check.Equal( 0.0, rig.Num( "array(1, 2):exists(3)" ), "exists past the end" );
			check.Equal( 1.0, rig.NumOf( "A = array(1, 2)\nA:remove(1)\nR = A:count()" ), "remove" );
			check.Equal( 0.0, rig.NumOf( "A = array(1, 2)\nA:clear()\nR = A:count()" ), "clear" );
			check.Equal( 2.0, rig.NumOf( "A = array(1, 2)\nB = A:clone()\nB:pushNumber(3)\nR = A:count()" ), "clone is a copy" );
			check.Equal( 2.0, rig.NumOf( "A = array(1, 2)\nB = A\nB:pushNumber(3)\nR = A:count() - 1" ), "assignment shares the array, like E2" );
			check.Equal( 4.0, rig.Num( "array(1, 2):add(array(3, 4)):count()" ), "add" );
			check.Equal( 3.0, rig.Num( "array(1, 2, 3):reverse()[1, number]" ), "reverse" );
			check.Equal( "a1b", rig.Str( "array(\"a\", 1, \"b\"):concat()" ), "concat" );
			check.Equal( "a, b", rig.Str( "array(\"a\", \"b\"):concat(\", \")" ), "concat with a separator" );
			check.Equal( 6.0, rig.Num( "array(1, 2, 3, \"x\"):sum()" ), "sum skips other types" );
			check.Equal( 1.0, rig.Num( "array(3, 1, 2):min()" ), "min" );
			check.Equal( 3.0, rig.Num( "array(3, 1, 2):max()" ), "max" );

			check.Equal( 0.0, rig.Num( "table():count()" ), "table()" );
			check.Equal( 5.0, rig.NumOf( "T = table()\nT:setNumber(\"a\", 5)\nR = T:number(\"a\")" ), "setNumber/number by string" );
			check.Equal( 5.0, rig.NumOf( "T = table()\nT:setNumber(1, 5)\nR = T:number(1)" ), "by number key" );
			check.Equal( "x", rig.StrOf( "T = table()\nT:setString(\"a\", \"x\")\nT:setString(2, \"y\")\nR = T:string(\"a\")" ), "strings" );
			check.Near( new Vector3( 1 ), rig.VecOf( "T = table()\nT:setVector(\"a\", vec(1))\nT:setVector(2, vec(2))\nR = T:vector(\"a\") + T:vector(2) - vec(2)" ), 0.001f, "vectors" );
			check.Equal( 3.0, rig.NumOf( "T = table()\nT:setAngle(\"a\", ang(1))\nT:setAngle(2, ang(2))\nR = T:angle(\"a\"):yaw() + T:angle(2):yaw()" ), "angles" );
			check.Equal( 1.0, rig.NumOf( "T = table()\nT:setEntity(\"a\", entity())\nT:setEntity(2, entity())\nR = (T:entity(\"a\") == entity()) & (T:entity(2) == entity())" ), "entities" );
			check.Equal( 3.0, rig.NumOf( "T = table()\nT:setArray(\"a\", array(1, 2))\nT:setArray(2, array(1))\nR = T:array(\"a\"):count() + T:array(2):count()" ), "arrays" );
			check.Equal( 7.0, rig.NumOf( "T = table()\nI = table()\nI:setNumber(\"n\", 7)\nT:setTable(\"a\", I)\nT:setTable(2, table())\nR = T:table(\"a\"):number(\"n\") + T:table(2):count()" ), "tables in tables" );
			check.Equal( 0.0, rig.NumOf( "T = table()\nT[\"a\", string] = \"x\"\nR = T[\"a\", number]" ), "a key of another type reads as the default" );
			check.Equal( 2.0, rig.NumOf( "T = table()\nT[\"a\", number] = 1\nT[\"b\", number] = 2\nR = T:count()" ), "count" );
			check.Equal( 1.0, rig.NumOf( "T = table()\nT[\"a\", number] = 1\nR = T:exists(\"a\") & !T:exists(\"b\")" ), "exists by string" );
			check.Equal( 1.0, rig.NumOf( "T = table()\nT[3, number] = 1\nR = T:exists(3)" ), "exists by number" );
			check.Equal( 0.0, rig.NumOf( "T = table()\nT[\"a\", number] = 1\nT:remove(\"a\")\nR = T:count()" ), "remove by string" );
			check.Equal( 0.0, rig.NumOf( "T = table()\nT[1, number] = 1\nT:remove(1)\nR = T:count()" ), "remove by number" );
			check.Equal( 0.0, rig.NumOf( "T = table()\nT[\"a\", number] = 1\nT:clear()\nR = T:count()" ), "clear" );
			check.Equal( "ab", rig.StrOf( "T = table()\nT[\"a\", number] = 1\nT[\"b\", number] = 2\nR = T:keys():concat()" ), "keys in insertion order" );
			check.Equal( 1.0, rig.NumOf( "T = table()\nT[\"a\", number] = 1\nC = T:clone()\nC[\"b\", number] = 2\nR = T:count()" ), "clone is a copy" );

			var self = rig.Chip( "@persist R\nT = table()\nT:setTable(\"me\", T)\nR = T:count()" );
			check.Equal( 0.0, CircuitChipTestRig.Number( self, "R" ), "a table can't hold itself" );
			var loop = rig.Chip( "@persist R\nA = table()\nB = table()\nA:setTable(\"b\", B)\nB:setTable(\"a\", A)\nR = B:count()" );
			check.Equal( 0.0, CircuitChipTestRig.Number( loop, "R" ), "two tables can't hold each other" );
			var deep = rig.Chip( "@persist R\nT = table()\nfor (I = 1, 20) { N = table()\nN:setTable(\"t\", T)\nT = N }\nC = T\nwhile (C:exists(\"t\")) { R++\nC = C:table(\"t\") }" );
			check.True( CircuitChipTestRig.Number( deep, "R" ) <= CircuitChipTable.MaxNesting + 1, $"tables stop nesting at {CircuitChipTable.MaxNesting} ({CircuitChipTestRig.Number( deep, "R" )})" );

			policy.MaxCollectionItems = 10;
			var full = rig.Chip( "@persist R\nA = array()\nfor (I = 1, 20) { A:pushNumber(I) }\nR = A:count()" );
			check.True( CircuitChipTestRig.Error( full ).Length > 0 || CircuitChipTestRig.Number( full, "R" ) <= 10, "arrays stop at MaxCollectionItems" );
			var fullTable = rig.Chip( "@persist R\nT = table()\nfor (I = 1, 20) { T[I, number] = I }\nR = T:count()" );
			check.True( CircuitChipTestRig.Error( fullTable ).Length > 0 || CircuitChipTestRig.Number( fullTable, "R" ) <= 10, "tables stop at MaxCollectionItems" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
