using Mod;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AssemblyCSharp.Mod.Xmap
{
	public class XmapData
	{
		private const int ID_MAP_HOME_BASE = 21;

		private const int ID_MAP_TTVT_BASE = 24;

		private const int ID_ITEM_CAPSUAL_VIP = 194;

		private const int ID_ITEM_CAPSUAL_NORMAL = 193;

		private const int ID_MAP_TPVGT = 19;

		private const int ID_MAP_TO_COLD = 109;

		public List<GroupMap> GroupMaps;

		public Dictionary<int, List<MapNext>> MyLinkMaps;

		public bool IsLoading;

		private bool IsLoadingCapsule;

		private long _capsuleWaitStartAt;

		private static long _lastCapsuleUsedAt;

		private Dictionary<int, List<MapNext>> _baseCache;

		private int _baseCacheGender = -1;

		private bool _baseCacheCanCold = false;

		private static XmapData _Instance;

		private XmapData()
		{
			GroupMaps = new List<GroupMap>();
			MyLinkMaps = null;
			IsLoading = false;
			IsLoadingCapsule = false;
		}

		public static XmapData Instance()
		{
			if (_Instance == null)
			{
				_Instance = new XmapData();
			}
			return _Instance;
		}

		public static void MarkCapsuleUsed()
		{
			_lastCapsuleUsedAt = mSystem.currentTimeMillis();
		}

		public void ResetLoading()
		{
			IsLoading = false;
			IsLoadingCapsule = false;
			Pk9rXmap.IsShowPanelMapTrans = true;
		}

		public void LoadLinkMaps()
		{
			IsLoading = true;
			IsLoadingCapsule = false;
		}

		public void Update()
		{
			try
			{
				if (!IsLoadingCapsule)
				{
					LoadLinkMapBase();
					List<int> walkWay = XmapAlgorithm.FindWay(TileMap.mapID, XmapController.IdMapEnd);
					bool isShortWalk = walkWay != null && walkWay.Count <= 3;
					if (!isShortWalk && CanUseCapsuleVip())
					{
						XmapController.UseCapsuleVip();
						IsLoadingCapsule = true;
						_capsuleWaitStartAt = mSystem.currentTimeMillis();
					}
					else if (!isShortWalk && CanUseCapsuleNormal())
					{
						XmapController.UseCapsuleNormal();
						IsLoadingCapsule = true;
						_capsuleWaitStartAt = mSystem.currentTimeMillis();
					}
					else
					{
						IsLoading = false;
					}
				}
				else if (!IsWaitInfoMapTrans())
				{
					LoadLinkMapCapsule();
					IsLoadingCapsule = false;
					IsLoading = false;
				}
				else if (mSystem.currentTimeMillis() - _capsuleWaitStartAt > 3000L)
				{
					// Timeout 3s nếu mở capsule đang hồi chiêu -> tạm bỏ qua capsule 10s, đi bộ waypoint luôn không treo
					_lastCapsuleUsedAt = mSystem.currentTimeMillis();
					Pk9rXmap.IsShowPanelMapTrans = true;
					IsLoadingCapsule = false;
					IsLoading = false;
				}
			}
			catch
			{
				Pk9rXmap.IsShowPanelMapTrans = true;
				IsLoadingCapsule = false;
				IsLoading = false;
			}
		}

		public void LoadGroupMapsFromFile(string path)
		{
			GroupMaps.Clear();
			try
			{
				using (StreamReader streamReader = new StreamReader(path))
				{
					string text;
					while ((text = streamReader.ReadLine()) != null)
					{
						text = text.Trim();
						if (!text.StartsWith("#") && !text.Equals(""))
						{
							string line2 = streamReader.ReadLine();
							if (line2 == null) break;
							List<int> idMaps = Array.ConvertAll(line2.Trim().Split(' '), (string s) => int.Parse(s)).ToList();
							GroupMaps.Add(new GroupMap(text, idMaps));
						}
					}
				}
			}
			catch (Exception ex)
			{
				GameScr.info1.addInfo("Vui lòng khởi động lại game", 0);
			}
			RemoveMapsHomeInGroupMaps();
		}

		private void RemoveMapsHomeInGroupMaps()
		{
			int cgender = Char.myCharz() != null ? Char.myCharz().cgender : 0;
			foreach (GroupMap groupMap in GroupMaps)
			{
				switch (cgender)
				{
				default:
					groupMap.IdMaps.Remove(21);
					groupMap.IdMaps.Remove(22);
					break;
				case 1:
					groupMap.IdMaps.Remove(21);
					groupMap.IdMaps.Remove(23);
					break;
				case 0:
					groupMap.IdMaps.Remove(22);
					groupMap.IdMaps.Remove(23);
					break;
				}
			}
		}

		private void LoadLinkMapCapsule()
		{
			AddKeyLinkMaps(TileMap.mapID);
			if (GameCanvas.panel == null || GameCanvas.panel.mapNames == null) return;
			string[] mapNames = GameCanvas.panel.mapNames;
			for (int i = 0; i < mapNames.Length; i++)
			{
				if (string.IsNullOrEmpty(mapNames[i])) continue;
				int idMapFromName = GetIdMapFromName(mapNames[i]);
				if (idMapFromName != -1)
				{
					int[] info = new int[1] { i };
					MyLinkMaps[TileMap.mapID].Add(new MapNext(idMapFromName, TypeMapNext.Capsule, info));
				}
			}
		}

		private void LoadLinkMapBase()
		{
			int gender = Char.myCharz() != null ? Char.myCharz().cgender : 0;
			bool canCold = Char.myCharz() != null && Char.myCharz().taskMaint != null && Char.myCharz().taskMaint.taskId > 30;
			if (_baseCache == null || _baseCacheGender != gender || _baseCacheCanCold != canCold)
			{
				MyLinkMaps = new Dictionary<int, List<MapNext>>();
				LoadLinkMapsFromFile("TextData/LinkMapsXmap.txt");
				LoadLinkMapsAutoWaypointFromFile("TextData/AutoLinkMapsWaypoint.txt");
				LoadLinkMapsHome();
				LoadLinkMapSieuThi();
				LoadLinkMapToCold();
				_baseCache = CloneLinkMaps(MyLinkMaps);
				_baseCacheGender = gender;
				_baseCacheCanCold = canCold;
			}
			else
			{
				MyLinkMaps = CloneLinkMaps(_baseCache);
			}
		}

		private static Dictionary<int, List<MapNext>> CloneLinkMaps(Dictionary<int, List<MapNext>> src)
		{
			var dst = new Dictionary<int, List<MapNext>>(src.Count);
			foreach (var kv in src)
			{
				dst[kv.Key] = new List<MapNext>(kv.Value);
			}
			return dst;
		}

		private void LoadLinkMapsFromFile(string path)
		{
			try
			{
				using (StreamReader streamReader = new StreamReader(path))
				{
					string text;
					while ((text = streamReader.ReadLine()) != null)
					{
						text = text.Trim();
						if (!text.StartsWith("#") && !text.Equals(""))
						{
							int[] array = Array.ConvertAll(text.Split(' '), (string s) => int.Parse(s));
							int num = array.Length - 3;
							int[] array2 = new int[num];
							Array.Copy(array, 3, array2, 0, num);
							LoadLinkMap(array[0], array[1], (TypeMapNext)array[2], array2);
						}
					}
				}
			}
			catch (Exception)
			{
				GameScr.info1.addInfo("Vui lòng khởi động lại game", 0);
			}
		}

		private void LoadLinkMapsAutoWaypointFromFile(string path)
		{
			try
			{
				using (StreamReader streamReader = new StreamReader(path))
				{
					string text;
					while ((text = streamReader.ReadLine()) != null)
					{
						text = text.Trim();
						if (text.StartsWith("#") || text.Equals(""))
						{
							continue;
						}
						int[] array = Array.ConvertAll(text.Split(' '), (string s) => int.Parse(s));
						for (int i = 0; i < array.Length; i++)
						{
							if (i != 0)
							{
								LoadLinkMap(array[i], array[i - 1], TypeMapNext.AutoWaypoint, null);
							}
							if (i != array.Length - 1)
							{
								LoadLinkMap(array[i], array[i + 1], TypeMapNext.AutoWaypoint, null);
							}
						}
					}
				}
			}
			catch (Exception)
			{
				GameScr.info1.addInfo("Vui lòng khởi động lại game", 0);
			}
		}

		private void LoadLinkMapsHome()
		{
			int cgender = Char.myCharz() != null ? Char.myCharz().cgender : 0;
			int num = 21 + cgender;
			int num2 = 7 * cgender;
			LoadLinkMap(num2, num, TypeMapNext.AutoWaypoint, null);
			LoadLinkMap(num, num2, TypeMapNext.AutoWaypoint, null);
		}

		private void LoadLinkMapSieuThi()
		{
			int cgender = Char.myCharz() != null ? Char.myCharz().cgender : 0;
			int idMapNext = 24 + cgender;
			int[] info = new int[2] { 10, 0 };
			LoadLinkMap(84, idMapNext, TypeMapNext.NpcMenu, info);
		}

		private void LoadLinkMapToCold()
		{
			if (Char.myCharz() != null && Char.myCharz().taskMaint != null && Char.myCharz().taskMaint.taskId > 30)
			{
				int[] info = new int[2] { 12, 0 };
				LoadLinkMap(19, 109, TypeMapNext.NpcMenu, info);
			}
		}

		public List<MapNext> GetMapNexts(int idMap)
		{
			if (CanGetMapNexts(idMap))
			{
				return MyLinkMaps[idMap];
			}
			return null;
		}

		public bool CanGetMapNexts(int idMap)
		{
			return MyLinkMaps != null && MyLinkMaps.ContainsKey(idMap);
		}

		private void LoadLinkMap(int idMapStart, int idMapNext, TypeMapNext type, int[] info)
		{
			AddKeyLinkMaps(idMapStart);
			MapNext item = new MapNext(idMapNext, type, info);
			MyLinkMaps[idMapStart].Add(item);
		}

		private void AddKeyLinkMaps(int idMap)
		{
			if (!MyLinkMaps.ContainsKey(idMap))
			{
				MyLinkMaps.Add(idMap, new List<MapNext>());
			}
		}

		private bool IsWaitInfoMapTrans()
		{
			return !Pk9rXmap.IsShowPanelMapTrans;
		}

		public static int GetIdMapFromPanelXmap(string mapName)
		{
			if (string.IsNullOrEmpty(mapName)) return -1;
			int id;
			return int.TryParse(mapName.Split(':')[0].Trim(), out id) ? id : -1;
		}

		public static Waypoint FindWaypoint(int idMap)
		{
			if (TileMap.vGo == null || TileMap.mapNames == null || idMap < 0 || idMap >= TileMap.mapNames.Length) return null;
			string targetName = (TileMap.mapNames[idMap] ?? "").Trim();
			if (string.IsNullOrEmpty(targetName)) return null;
			for (int i = 0; i < TileMap.vGo.size(); i++)
			{
				Waypoint waypoint = (Waypoint)TileMap.vGo.elementAt(i);
				if (waypoint == null || waypoint.popup == null || waypoint.popup.says == null) continue;
				if (string.Equals(XmapData.GetTextPopup(waypoint.popup), targetName, StringComparison.OrdinalIgnoreCase))
				{
					return waypoint;
				}
			}
			return null;
		}

		public static int GetPosWaypointX(Waypoint waypoint)
		{
			if (waypoint.maxX < 60)
			{
				return System.Math.Max(10, waypoint.maxX - Res.random(2, 5));
			}
			if (waypoint.minX > TileMap.pxw - 60)
			{
				return System.Math.Min(TileMap.pxw - 10, waypoint.minX + Res.random(2, 5));
			}
			return (waypoint.maxX + waypoint.minX) / 2 + Res.random(-5, 5);
		}

		public static int GetPosWaypointY(Waypoint waypoint, int targetX)
		{
			int landingY = waypoint.popup != null
				? GameEvents.FindLandingY(waypoint.popup.cx + waypoint.popup.cw / 2, waypoint.popup.cy + waypoint.popup.ch)
				: GameEvents.FindLandingY(targetX, waypoint.maxY);
			int y = System.Math.Min((int)waypoint.maxY, landingY);
			return y > 0 ? y : System.Math.Max(24, (int)waypoint.maxY);
		}

		public static bool IsMyCharDie()
		{
			if (Char.myCharz() == null) return true;
			if (Char.myCharz().statusMe != 14)
			{
				return Char.myCharz().cHP <= 0;
			}
			return true;
		}

		public static bool CanNextMap()
		{
			if (!Char.isLoadingMap && !Char.ischangingMap)
			{
				return !Controller.isStopReadMessage;
			}
			return false;
		}

		private static int GetIdMapFromName(string mapName)
		{
			if (string.IsNullOrEmpty(mapName) || TileMap.mapNames == null || Char.myCharz() == null) return -1;
			int cgender = Char.myCharz().cgender;
			if (mapName.Equals("Về nhà")) return 21 + cgender;
			if (mapName.Equals("Trạm tàu vũ trụ")) return 24 + cgender;
			if (mapName.Contains("Về chỗ cũ: "))
			{
				mapName = mapName.Replace("Về chỗ cũ: ", "");
				int retId = Pk9rXmap.IdMapCapsuleReturn;
				if (retId >= 0 && retId < TileMap.mapNames.Length && TileMap.mapNames[retId] != null && TileMap.mapNames[retId].Equals(mapName))
				{
					return retId;
				}
				if (mapName.Equals("Rừng đá")) return -1;
			}
			for (int i = 0; i < TileMap.mapNames.Length; i++)
			{
				if (TileMap.mapNames[i] != null && mapName.Equals(TileMap.mapNames[i])) return i;
			}
			return -1;
		}

		private static string GetTextPopup(PopUp popUp)
		{
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 0; i < popUp.says.Length; i++)
			{
				stringBuilder.Append(popUp.says[i]);
				stringBuilder.Append(" ");
			}
			return stringBuilder.ToString().Trim();
		}

		public static bool CanUseCapsuleNormal()
		{
			if (!IsMyCharDie() && Pk9rXmap.IsUseCapsuleNormal && mSystem.currentTimeMillis() - _lastCapsuleUsedAt >= 10500L)
			{
				return HasItemCapsuleNormal();
			}
			return false;
		}

		public static bool HasItemCapsuleNormal()
		{
			if (Char.myCharz() == null || Char.myCharz().arrItemBag == null) return false;
			Item[] arrItemBag = Char.myCharz().arrItemBag;
			for (int i = 0; i < arrItemBag.Length; i++)
			{
				if (arrItemBag[i] != null && arrItemBag[i].template != null && arrItemBag[i].template.id == 193) return true;
			}
			return false;
		}

		private static bool CanUseCapsuleVip()
		{
			if (!IsMyCharDie() && Pk9rXmap.IsUseCapsuleVip && mSystem.currentTimeMillis() - _lastCapsuleUsedAt >= 10500L)
			{
				return HasItemCapsuleVip();
			}
			return false;
		}

		private static bool HasItemCapsuleVip()
		{
			if (Char.myCharz() == null || Char.myCharz().arrItemBag == null) return false;
			Item[] arrItemBag = Char.myCharz().arrItemBag;
			for (int i = 0; i < arrItemBag.Length; i++)
			{
				if (arrItemBag[i] != null && arrItemBag[i].template != null && arrItemBag[i].template.id == 194) return true;
			}
			return false;
		}
	}
}
