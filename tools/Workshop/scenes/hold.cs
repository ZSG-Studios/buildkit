var inventory = player.GetComponent<PlayerInventory>();
var path = "access/weapons/__SLUG__.prefab";
if ( !inventory.HasWeapon( GameObject.GetPrefab( path ) ) ) inventory.Pickup( path, false );
var weapon = inventory.Weapons.FirstOrDefault( x => x.GameObject.Name.Contains( "__SLUG__", StringComparison.OrdinalIgnoreCase ) );
if ( !weapon.IsValid() ) return "FAILED no __SLUG__";
if ( inventory.ActiveWeapon != weapon ) inventory.SwitchWeapon( weapon );
return "ok";
