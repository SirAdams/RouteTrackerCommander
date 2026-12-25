using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;
using EliteDangerousCore;
using EliteDangerousCore.DB;
using EMK.LightGeometry;
using RouteTrackerCommander;
using SQLLiteExtensions;

namespace EDDiscovery.UserControls
{
    public partial class CommanderSurveyorPanel
    {
        private const string SavedWaypointOrderSetting = "routewaypointorder";
        private const string SavedAutomaticWaypointSetting = "routeautopos";
        private Timer savedRouteRefreshTimer;
        private string savedRouteName;
        private SavedRouteClass savedRouteDefinition;
        private int savedAutomaticWaypoint = -1;

        private bool RefreshSavedRoute()
        {
            if (savedRouteName == null || loadingCommander || IsClosed || IsDisposed) return false;

            if (!TryReadSavedRoute(savedRouteName, out var route)) return false;

            if (SameSavedRoute(route, savedRouteDefinition)) return false;

            // Resolve missing coordinates for tracking without writing over a concurrent expedition save.
            currentRoute = RouteWithKnownCoordinates(route);
            savedRouteDefinition = route;
            currentRouteManualTarget = CheckSavedWaypointOrder(route, currentRouteManualTarget, true);
            InvalidateRouteGeometry();
            if (currentRoute == null) lastsystemonroute = null;
            return true;
        }

        private static bool SameSavedRoute(SavedRouteClass route, SavedRouteClass previous)
        {
            if (ReferenceEquals(route, previous)) return true;
            return route != null && previous != null && route.Id == previous.Id && route.EDSM == previous.EDSM
                && route.Equals(previous)
                && route.Systems.Zip(previous.Systems,
                    (a, b) => a.X.Equals(b.X) && a.Y.Equals(b.Y) && a.Z.Equals(b.Z)).All(equal => equal);
        }

        private static bool TryReadSavedRoute(string name, out SavedRouteClass route)
        {
            try
            {
                route = ReadSavedRoute(name);
                return true;
            }
            catch (SQLProcessingThreadException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                route = null;
                return false;
            }
        }

        private static SavedRouteClass ReadSavedRoute(string name)
        {
            // Use one database snapshot, including the row order used by GetAllSavedRoutes.
            return UserDatabase.Instance.DBRead(connection =>
            {
                using (var command = connection.CreateCommand(@"
                    SELECT r.id, r.name, r.start, r.end, r.Status, s.systemname, s.note, s.X, s.Y, s.Z
                    FROM routes_expeditions r LEFT JOIN route_systems s ON s.routeid = r.id
                    WHERE r.name = @name ORDER BY s.id"))
                {
                    command.AddParameterWithValue("@name", name);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read()) return null;

                        var waypoints = new List<SavedRouteClass.SystemEntry>();
                        var route = new SavedRouteClass(reader, waypoints);
                        do
                        {
                            if (!reader.IsDBNull(5))
                                waypoints.Add(new SavedRouteClass.SystemEntry(reader.GetString(5),
                                    reader[6] as string ?? "", reader.GetDouble(7), reader.GetDouble(8), reader.GetDouble(9)));
                        }
                        while (reader.Read());

                        return route;
                    }
                }
            });
        }

        private static SavedRouteClass RouteWithKnownCoordinates(SavedRouteClass route)
        {
            if (route == null || route.Systems.All(waypoint => waypoint.HasCoordinate)) return route;

            var waypoints = new List<SavedRouteClass.SystemEntry>(route.Systems.Count);
            foreach (var waypoint in route.Systems)
            {
                var system = waypoint.HasCoordinate ? null : SystemCache.FindSystem(waypoint.Name);
                waypoints.Add(system?.HasCoordinate != true ? waypoint :
                    new SavedRouteClass.SystemEntry(waypoint.Name, waypoint.Note, system.X, system.Y, system.Z));
            }

            return new SavedRouteClass(route.Name, waypoints)
            {
                Id = route.Id, StartDateUTC = route.StartDateUTC, EndDateUTC = route.EndDateUTC, EDSM = route.EDSM
            };
        }

        private SavedRouteClass.ClosestInfo GetSavedAutomaticTarget(ISystem position)
        {
            var waypoints = GetRouteSystems();
            int target = savedAutomaticWaypoint < 0
                ? waypoints.FindIndex(wp => RouteSystemNames.Equal(position.Name, wp.Item1.Name))
                : waypoints.FindIndex(wp => wp.Item2 >= savedAutomaticWaypoint);
            if (target < 0) return currentRoute.ClosestTo(position, -1);

            // Once at a waypoint, follow the saved order even on jumps away from the straight path.
            while (target < waypoints.Count - 1 && RouteSystemNames.Equal(position.Name, waypoints[target].Item1.Name))
                target++;

            var next = waypoints[target];
            if (savedAutomaticWaypoint != next.Item2)
            {
                savedAutomaticWaypoint = next.Item2;
                if (commanderId >= 0) PutSetting(SavedAutomaticWaypointSetting, savedAutomaticWaypoint);
            }

            double remaining = 0;
            for (int i = target + 1; i < waypoints.Count; i++)
                remaining += waypoints[i - 1].Item1.Distance(waypoints[i].Item1);

            var previous = target > 0 ? waypoints[target - 1] : null;
            double deviation = 0;
            if (previous != null)
            {
                var start = new Point3D(previous.Item1.X, previous.Item1.Y, previous.Item1.Z);
                var end = new Point3D(next.Item1.X, next.Item1.Y, next.Item1.Z);
                var here = new Point3D(position.X, position.Y, position.Z);
                double fraction = start.InterceptPercent(end, here);
                deviation = double.IsNaN(fraction)
                    ? start.Distance(here)
                    : start.PointAlongPath(end, Math.Max(0, Math.Min(1, fraction))).Distance(here);
            }

            return new SavedRouteClass.ClosestInfo(previous?.Item1, next.Item1,
                waypoints[0].Item1, waypoints[waypoints.Count - 1].Item1,
                next.Item2, previous?.Item3.Note ?? "", next.Item3.Note,
                deviation, remaining, position.Distance(next.Item1));
        }

        private int CheckSavedWaypointOrder(SavedRouteClass route, int manualPosition, bool restoring)
        {
            if (commanderId < 0) return manualPosition;
            if (route == null)
            {
                ClearSavedAutomaticWaypoint();
                return -1;
            }

            string order;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            using (var hash = SHA256.Create())
            {
                foreach (var waypoint in route.Systems) writer.Write(waypoint.Name);
                writer.Flush();
                stream.Position = 0;
                order = Convert.ToBase64String(hash.ComputeHash(stream));
            }

            var previousOrder = GetSetting(SavedWaypointOrderSetting, "");
            if (restoring && previousOrder == order)
            {
                savedAutomaticWaypoint = GetSetting(SavedAutomaticWaypointSetting, -1);
                return manualPosition;
            }

            ClearSavedAutomaticWaypoint();
            if (previousOrder == order) return manualPosition;

            // Existing profiles have no order fingerprint until their first load after updating.
            if (restoring && previousOrder.Length > 0 && manualPosition >= 0)
            {
                PutSetting(dbRouteManualPos, -1);
                manualPosition = -1;
            }
            PutSetting(SavedWaypointOrderSetting, order);
            return manualPosition;
        }

        private void ClearSavedAutomaticWaypoint()
        {
            savedAutomaticWaypoint = -1;
            if (GetSetting(SavedAutomaticWaypointSetting, -1) != -1)
                PutSetting(SavedAutomaticWaypointSetting, -1);
        }
    }
}
