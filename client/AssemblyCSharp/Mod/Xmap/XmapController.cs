using Mod;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AssemblyCSharp.Mod.Xmap
{
	
	public class XmapController : IActionListener
	{
		
		// Token: 0x06000A45 RID: 2629
		[DllImport("kernel32")]
		private static extern long GetPrivateProfileString(string section, string key, string def, StringBuilder retVal, int size, string filepath);



		private const int TIME_DELAY_NEXTMAP_TDLT = 260;

		private const int TIME_DELAY_RENEXTMAP_TDLT = 420;

		private const int TIME_DELAY_NEXTMAP_WALK = 850;

		private const int TIME_DELAY_RENEXTMAP_WALK = 1350;

		private static int GetDelayNextMap()
		{
			return AssemblyCSharp.Mod.GameEvents.IsTDLTActive() ? TIME_DELAY_NEXTMAP_TDLT : TIME_DELAY_NEXTMAP_WALK;
		}

		private static int GetDelayReNextMap()
		{
			return AssemblyCSharp.Mod.GameEvents.IsTDLTActive() ? TIME_DELAY_RENEXTMAP_TDLT : TIME_DELAY_RENEXTMAP_WALK;
		}

		private const int ID_ITEM_CAPSULE_VIP = 194;

		private const int ID_ITEM_CAPSULE = 193;

		private const int ID_ICON_ITEM_TDLT = 4387;

		private static readonly XmapController _Instance = new XmapController();

		public static int IdMapEnd;

		private static List<int> WayXmap;

		private static int IndexWay;

		private static bool IsNextMapFailed;

		private static bool IsWait;

		private static long TimeStartWait;

		private static long TimeWait;

		private static bool IsWaitNextMap;

		private static int _sameStepRetries;

		public static void Update()
		{
			if (XmapData.Instance().IsLoading)
			{
				return;
			}
			// Nếu đã đổi sang map kế tiếp (hoặc đã tới đích) -> phá wait ngay lập tức, không chờ mù 800ms x2!
			if (WayXmap != null && WayXmap.Count > 0)
			{
				if (TileMap.mapID == WayXmap[WayXmap.Count - 1] && !XmapData.IsMyCharDie())
				{
					IsWait = false;
					IsWaitNextMap = false;
					FinishXmap();
					return;
				}
				if (IndexWay + 1 < WayXmap.Count && TileMap.mapID == WayXmap[IndexWay + 1])
				{
					IndexWay++;
					_sameStepRetries = 0;
					IsWaitNextMap = false;
					Wait(GetDelayNextMap());
					return;
				}
			}

			if (IsWaiting())
			{
				return;
			}
			if (IsNextMapFailed)
			{
				XmapData.Instance().MyLinkMaps = null;
				WayXmap = null;
				_sameStepRetries = 0;
				IsNextMapFailed = false;
				return;
			}
			if (WayXmap == null)
			{
				if (XmapData.Instance().MyLinkMaps == null)
				{
					XmapData.Instance().LoadLinkMaps();
					return;
				}
				WayXmap = XmapAlgorithm.FindWay(TileMap.mapID, IdMapEnd);
				IndexWay = 0;
				_sameStepRetries = 0;
				if (WayXmap == null)
				{
					GameScr.info1.addInfo("Không thể tìm thấy đường đi", 0);
					FinishXmap();
					return;
				}
			}
			if (TileMap.mapID == WayXmap[WayXmap.Count - 1] && !XmapData.IsMyCharDie())
			{
				FinishXmap();
			}
			else if (IndexWay < WayXmap.Count && TileMap.mapID == WayXmap[IndexWay])
			{
				if (XmapData.IsMyCharDie())
				{
					Service.gI().returnTownFromDead();
					IsWaitNextMap = true;
					IsNextMapFailed = true;
					Wait(GetDelayReNextMap());
				}
				else if (XmapData.CanNextMap())
				{
					if (IndexWay + 1 >= WayXmap.Count)
					{
						FinishXmap();
						return;
					}
					_sameStepRetries++;
					if (_sameStepRetries > 5)
					{
						_sameStepRetries = 0;
						IsNextMapFailed = true;
						return;
					}
					NextMap(WayXmap[IndexWay + 1]);
					IsWaitNextMap = true;
					Wait(GetDelayReNextMap());
				}
				else
				{
					Wait(GetDelayNextMap());
				}
			}
			else if (IndexWay + 1 < WayXmap.Count && TileMap.mapID == WayXmap[IndexWay + 1])
			{
				IndexWay++;
				_sameStepRetries = 0;
				IsWaitNextMap = false;
			}
			else
			{
				IsNextMapFailed = true;
			}
		}

		public void perform(int idAction, object p)
		{
			if (idAction == 1)
			{
				ShowPanelXmap((List<int>)p);
			}
		}

		private static void Wait(int time)
		{
			IsWait = true;
			TimeStartWait = mSystem.currentTimeMillis();
			TimeWait = time;
		}

		private static bool IsWaiting()
		{
			if (IsWait && mSystem.currentTimeMillis() - TimeStartWait >= TimeWait)
			{
				IsWait = false;
			}
			return IsWait;
		}

		public static void ShowXmapMenu()
		{
            XmapData.Instance().LoadGroupMapsFromFile("TextData/GroupMapsXmap.txt");
            MyVector myVector = new MyVector();
			foreach (GroupMap groupMap in XmapData.Instance().GroupMaps)
			{
				myVector.addElement(new Command(groupMap.NameGroup, _Instance, 1, groupMap.IdMaps));
			}
			GameCanvas.menu.startAt(myVector, 3);
		}
       
      
        public static void ShowPanelXmap(List<int> idMaps)
		{
			if (idMaps == null || GameCanvas.panel == null) return;
			Pk9rXmap.IsMapTransAsXmap = true;
			int count = idMaps.Count;
			GameCanvas.panel.mapNames = new string[count];
			GameCanvas.panel.planetNames = new string[count];
			for (int i = 0; i < count; i++)
			{
                int mapId = idMaps[i];
                string text = (TileMap.mapNames != null && mapId >= 0 && mapId < TileMap.mapNames.Length) ? TileMap.mapNames[mapId] : "";
                GameCanvas.panel.mapNames[i] = mapId + ": " + text;
				GameCanvas.panel.planetNames[i] = NetProfileMap.HudShortPrefix();
			}
			GameCanvas.panel.setTypeMapTrans();
			GameCanvas.panel.show();
		}

		public static void StartRunToMapId(int idMap)
		{
			if (!Pk9rXmap.IsXmapRunning || IdMapEnd != idMap)
			{
				IdMapEnd = idMap;
				WayXmap = null;
				IndexWay = 0;
				_sameStepRetries = 0;
				IsNextMapFailed = false;
				IsWait = false;
				IsWaitNextMap = false;
				XmapData.Instance().ResetLoading();
				XmapData.Instance().MyLinkMaps = null;
			}
			Pk9rXmap.IsXmapRunning = true;
		}

		public static void FinishXmap()
		{
			Pk9rXmap.IsXmapRunning = false;
			_sameStepRetries = 0;
			IsNextMapFailed = false;
			IsWait = false;
			IsWaitNextMap = false;
			XmapData.Instance().ResetLoading();
			XmapData.Instance().MyLinkMaps = null;
			WayXmap = null;
			Char.ischangingMap = false;
			Char.isLoadingMap = false;
			Controller.isStopReadMessage = false;
			GameScr.lockTick = 0;
			InfoDlg.hide();
		}

		public static void SaveIdMapCapsuleReturn()
		{
			Pk9rXmap.IdMapCapsuleReturn = TileMap.mapID;
		}

		private static void NextMap(int idMapNext)
		{
			List<MapNext> mapNexts = XmapData.Instance().GetMapNexts(TileMap.mapID);
			if (mapNexts != null)
			{
				foreach (MapNext item in mapNexts)
				{
					if (item.MapID == idMapNext)
					{
						NextMap(item);
						return;
					}
				}
			}
			GameScr.info1.addInfo("Lỗi tại dữ liệu", 0);
		}

		private static void NextMap(MapNext mapNext)
		{
			switch (mapNext.Type)
			{
			case TypeMapNext.AutoWaypoint:
				NextMapAutoWaypoint(mapNext);
				break;
			case TypeMapNext.NpcMenu:
				NextMapNpcMenu(mapNext);
				break;
			case TypeMapNext.NpcPanel:
				NextMapNpcPanel(mapNext);
				break;
			case TypeMapNext.Position:
				NextMapPosition(mapNext);
				break;
			case TypeMapNext.Capsule:
				NextMapCapsule(mapNext);
				break;
			}
		}

		private static void NextMapAutoWaypoint(MapNext mapNext)
		{
			Waypoint waypoint = XmapData.FindWaypoint(mapNext.MapID);
            
            if (waypoint != null)
			{
				int posWaypointX = XmapData.GetPosWaypointX(waypoint);
				int posWaypointY = XmapData.GetPosWaypointY(waypoint);
				MoveMyChar(posWaypointX, posWaypointY);
				RequestChangeMap(waypoint);
			}
		}

		private static void NextMapNpcMenu(MapNext mapNext)
		{
			if (mapNext.Info == null || mapNext.Info.Length == 0) return;
			int num = mapNext.Info[0];
			Npc npc = GameScr.findNPCInMap((short)num);
			if (npc == null) return;
			MoveMyChar(npc.cx, npc.cy);
			bool isStationMap = (TileMap.mapID == 24 || TileMap.mapID == 25 || TileMap.mapID == 26 || TileMap.mapID == 84);
			if (isStationMap && GameCanvas.menu != null && GameCanvas.menu.showMenu && GameCanvas.menu.menuItems != null)
			{
				string kw = (mapNext.MapID == 24) ? "Trái Đất" : ((mapNext.MapID == 25) ? "Namếc" : ((mapNext.MapID == 26) ? "Xayda" : "Siêu thị"));
				string kwAlt = (mapNext.MapID == 24) ? "trai dat" : ((mapNext.MapID == 25) ? "namek" : ((mapNext.MapID == 26) ? "xayda" : "sieu thi"));
				for (int m = 0; m < GameCanvas.menu.menuItems.size(); m++)
				{
					Command cmd = GameCanvas.menu.menuItems.elementAt(m) as Command;
					if (cmd != null && !string.IsNullOrEmpty(cmd.caption) &&
					    (cmd.caption.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
					     cmd.caption.IndexOf(kwAlt, StringComparison.OrdinalIgnoreCase) >= 0))
					{
						GameCanvas.menu.menuSelectedItem = m;
						Service.gI().confirmMenu((short)num, (sbyte)m);
						GameCanvas.menu.showMenu = false;
						return;
					}
				}
			}
			Service.gI().openMenu(num);
			for (int i = 1; i < mapNext.Info.Length; i++)
			{
				int num2 = mapNext.Info[i];
				Service.gI().confirmMenu((short)num, (sbyte)num2);
				Effect2.vEffect2Outside.removeAllElements();
				Effect2.vEffect2.removeAllElements();
			}
		}

		private static void NextMapNpcPanel(MapNext mapNext)
		{
			if (mapNext.Info == null || mapNext.Info.Length < 3) return;
			int num = mapNext.Info[0];
			int num2 = mapNext.Info[1];
			int selected = mapNext.Info[2];
			Service.gI().openMenu(num);
			Service.gI().confirmMenu((short)num, (sbyte)num2);
			Service.gI().requestMapSelect(selected);
		}

		private static void NextMapPosition(MapNext mapNext)
		{
			if (mapNext.Info == null || mapNext.Info.Length < 2) return;
			int x = mapNext.Info[0];
			int y = mapNext.Info[1];
			MoveMyChar(x, y);
			Service.gI().requestChangeMap();
			Service.gI().getMapOffline();
		}

		private static void NextMapCapsule(MapNext mapNext)
		{
			if (mapNext.Info == null || mapNext.Info.Length < 1) return;
			SaveIdMapCapsuleReturn();
			XmapData.MarkCapsuleUsed();
			int selected = mapNext.Info[0];
			Service.gI().requestMapSelect(selected);
			// Nếu lần tới vẫn chưa đổi map thì ép tính lại đường luôn vì gói capsule chỉ chọn được 1 lần
			if (_sameStepRetries >= 2)
			{
				IsNextMapFailed = true;
			}
		}

		public static void UseCapsuleNormal()
		{
			Pk9rXmap.IsShowPanelMapTrans = false;
			if (Char.myCharz() == null) return;
			Item[] arrItemBag = Char.myCharz().arrItemBag;
			if (arrItemBag == null) return;
			for (int i = 0; i < arrItemBag.Length; i++)
			{
				if (arrItemBag[i] != null && arrItemBag[i].template != null && arrItemBag[i].template.id == 193)
				{
					sbyte bagIdx = (sbyte)(arrItemBag[i].indexUI >= 0 ? arrItemBag[i].indexUI : i);
					Service.gI().useItem(0, 1, bagIdx, -1);
					break;
				}
			}
		}

		public static void UseCapsuleVip()
		{
			Pk9rXmap.IsShowPanelMapTrans = false;
			if (Char.myCharz() == null) return;
			Item[] arrItemBag = Char.myCharz().arrItemBag;
			if (arrItemBag == null) return;
			for (int i = 0; i < arrItemBag.Length; i++)
			{
				if (arrItemBag[i] != null && arrItemBag[i].template != null && arrItemBag[i].template.id == 194)
				{
					sbyte bagIdx = (sbyte)(arrItemBag[i].indexUI >= 0 ? arrItemBag[i].indexUI : i);
					Service.gI().useItem(0, 1, bagIdx, -1);
					break;
				}
			}
		}

		public static void HideInfoDlg()
		{
			InfoDlg.hide();
		}

		private static void MoveMyChar(int x, int y)
		{
			var c = global::Char.myCharz();
			if (c == null) return;
			c.currentMovePoint = null;
			if (c.vMovePoints != null) c.vMovePoints.removeAllElements();
			c.cvx = 0;
			c.cvy = 0;
			c.cx = x;
			c.cy = y;
			c.cxSend = -1;
			c.cySend = -1;
			Service.gI().charMove();
		}

		private static void RequestChangeMap(Waypoint waypoint)
		{
			if (global::Char.myCharz() != null)
			{
				global::Char.myCharz().mobFocus = null;
				global::Char.myCharz().npcFocus = null;
				global::Char.myCharz().charFocus = null;
			}
			if (waypoint.isOffline)
			{
				Service.gI().getMapOffline();
			}
			else
			{
				Service.gI().requestChangeMap();
			}
		}
	}
}
