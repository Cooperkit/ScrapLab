-- ScrapLab World Map Link v6.
-- Exports authoritative Overworld cell layout plus a compact library of the
-- game's real terrain height/color/material samples. The bridge is read-only:
-- it never changes terrain, cells, save storage, or world objects.

local SL_MAP_ROOT = "$SURVIVAL_DATA/ScrapLab/MapLink/Exchange/"
local SL_MAP_SCHEMA = 3
local SL_MAP_CELL_CHUNK_SIZE = 256
local SL_MAP_SURFACE_CHUNK_SIZE = 32
local SL_MAP_CELLS_PER_TICK = 128
local SL_MAP_PROFILES_PER_TICK = 64
local SL_MAP_SURFACE_RESOLUTION = 9
local SL_MAP_CACHE_SCHEMA = 1
local SL_MAP_CACHE_VERSION = 1
local SL_MAP_PREFIX = "[ScrapLab Map Link] "
local SL_MAP_ORIENTATION_PATH = SL_MAP_ROOT .. "orientation.json"
local SL_MAP_ORIENTATION_RADIUS = 192
local SL_MAP_CREATION_PATH = SL_MAP_ROOT .. "creation-transform.json"
local SL_MAP_CREATION_AIM_RANGE = 96
local SL_MAP_CREATION_HOST_RADIUS = 112
local SL_MAP_CREATION_HINT_TOLERANCE = 0.75
local SL_MAP_CREATION_MAX_BODIES = 128
local SL_MAP_CREATION_MAX_SHAPES = 4096
local SL_MAP_CREATION_LOG_SHAPES = 48
local SL_MAP_CREATION_EXPECTED_CELL_X = -20
local SL_MAP_CREATION_EXPECTED_CELL_Y = -1
local SL_MAP_CREATION_EXPECTED_STABLE_ID = "4b9d33eebdda9deb8d8cec0c"
local SL_MAP_CREATION_EXPECTED_SAVED_BODY_ID = 14030
local SL_MAP_CREATION_EXPECTED_BODY_COUNT = 1
local SL_MAP_CREATION_EXPECTED_SHAPE_COUNT = 80
local SL_MAP_CREATION_EXPECTED_BLOCK_COUNT = 2436
local SL_MAP_CREATION_EXPECTED_PART_COUNT = 70
local SL_MAP_CREATION_EXPECTED_REPRESENTATIVE_UUID = "e22c8acb-151f-4837-ba32-7c61896b4eec"
local SL_MAP_ORIENTATION_TARGETS = {
	["712a5ebd-0793-49ba-b1ef-681a8fdceba6"] = "Obj Hideout Button",
	["d1840356-ad77-4505-a9a0-10d11a77986f"] = "Obj Hideout Dropoff",
	["3a135dd2-510c-434b-b019-ce077042a5c8"] = "Obj Packingstation Crateload",
	["46d9239a-e0b7-4baf-96d4-6a1c9f75b865"] = "Bq Creation First Car",
	["6e8c1c32-413f-437e-b782-0c0cf889b6a7"] = "Bq Creation Advanced Car"
}

local function slMapLog( message )
	sm.log.info( SL_MAP_PREFIX .. tostring( message ) )
end

local function slMapHost( player )
	local players = sm.player.getAllPlayers()
	return players and players[1] and player and players[1].id == player.id
end

local function slMapMessage( self, player, message )
	slMapLog( message )
	if player then self.network:sendToClient( player, "cl_slMapLinkMessage", tostring( message ) ) end
end

local function slMapOpen( path )
	local ok, value = pcall( function() return sm.json.open( path ) end )
	if ok and type( value ) == "table" then return value end
	return nil
end

local function slMapSave( value, path )
	local ok, failure = pcall( function() sm.json.save( value, path ) end )
	if not ok then return false, tostring( failure ) end
	-- Do not immediately verify an overwritten file through sm.json.open here.
	-- Scrap Mechanic caches JSON reads for paths such as latest.json and
	-- progress.json, so opening the path directly after sm.json.save can return
	-- the previous generation and falsely fail an otherwise successful export.
	-- The desktop importer performs the authoritative disk read, schema checks,
	-- chunk-count checks, and commit-last validation before accepting a snapshot.
	return true, ""
end

local function slMapRounded( value )
	return math.floor( ( tonumber( value ) or 0 ) * 1000000 + 0.5 ) / 1000000
end

local function slMapVectorRecord( value )
	return {
		X = slMapRounded( value and value.x ),
		Y = slMapRounded( value and value.y ),
		Z = slMapRounded( value and value.z )
	}
end

local function slMapQuaternionRecord( value )
	return {
		X = slMapRounded( value and value.x ),
		Y = slMapRounded( value and value.y ),
		Z = slMapRounded( value and value.z ),
		W = slMapRounded( value and value.w )
	}
end

local function slMapOptional( callback, fallback )
	local ok, value = pcall( callback )
	if ok and value ~= nil then return value end
	return fallback
end

local function slMapVectorDistance( a, b )
	if not a or not b then return -1 end
	return slMapRounded( ( a - b ):length() )
end

local function slMapAxes( rotation )
	return {
		X = slMapVectorRecord( rotation * sm.vec3.new( 1, 0, 0 ) ),
		Y = slMapVectorRecord( rotation * sm.vec3.new( 0, 1, 0 ) ),
		Z = slMapVectorRecord( rotation * sm.vec3.new( 0, 0, 1 ) )
	}
end

local function slMapCreationAimHint()
	local hit, result = sm.localPlayer.getRaycast( SL_MAP_CREATION_AIM_RANGE )
	if not hit or not result then return nil end
	local ok, shape = pcall( function() return result:getShape() end )
	if not ok or not shape or not sm.exists( shape ) then return nil end
	return {
		ShapeId = tostring( shape:getId() ),
		Uuid = tostring( shape:getShapeUuid() ),
		Position = slMapVectorRecord( shape.worldPosition )
	}
end

local function slMapOrientationLine( record )
	local p, q = record.Position, record.Rotation
	local x, y, z = record.LocalX, record.LocalY, record.LocalZ
	return string.format(
		"ORIENTATION %s | %s | id=%s | pos=(%.6f,%.6f,%.6f) | q=(%.6f,%.6f,%.6f,%.6f) | X=(%.6f,%.6f,%.6f) | Y=(%.6f,%.6f,%.6f) | Z=(%.6f,%.6f,%.6f)",
		record.Name, record.Uuid, record.ShapeId,
		p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
		x.X, x.Y, x.Z, y.X, y.Y, y.Z, z.X, z.Y, z.Z )
end

local function slMapOrientationProbe( self, player )
	local character = player and player.character
	if not character or not sm.exists( character ) then
		return false, "The host character is unavailable. Load the Overworld first."
	end
	local playerPosition = character.worldPosition
	local cellX = math.floor( playerPosition.x / 64 )
	local cellY = math.floor( playerPosition.y / 64 )
	local records, seen = {}, {}
	local search = { NearbyShapeCount = 0, LoadedBodyCount = 0, LoadedShapeCount = 0 }
	local function inspectShape( shape, source )
		if not shape or not sm.exists( shape ) then return end
		local uuidText = tostring( shape:getShapeUuid() )
		local name = SL_MAP_ORIENTATION_TARGETS[uuidText]
		if not name then return end
		local position = shape.worldPosition
		local distance = ( position - playerPosition ):length()
		if distance > SL_MAP_ORIENTATION_RADIUS then return end
		local shapeId = tostring( shape:getId() )
		local key = uuidText .. ":" .. shapeId
		if seen[key] then return end
		seen[key] = true
		local rotation = shape.worldRotation
		local record = {
			Name = name, Uuid = uuidText, ShapeId = shapeId, Source = source,
			Distance = slMapRounded( distance ),
			CellX = math.floor( position.x / 64 ),
			CellY = math.floor( position.y / 64 ),
			Position = slMapVectorRecord( position ),
			Rotation = slMapQuaternionRecord( rotation ),
			LocalX = slMapVectorRecord( rotation * sm.vec3.new( 1, 0, 0 ) ),
			LocalY = slMapVectorRecord( rotation * sm.vec3.new( 0, 1, 0 ) ),
			LocalZ = slMapVectorRecord( rotation * sm.vec3.new( 0, 0, 1 ) )
		}
		records[#records + 1] = record
		slMapLog( slMapOrientationLine( record ) )
	end

	-- sm.cell.getInteractablesByUuid is world-script-context sensitive. This
	-- command runs on SurvivalGame, so begin with the engine's spatial shape
	-- query and use the same loaded-body enumeration as FindFirstInteractable
	-- in Survival/Scripts/util.lua when the spatial query finds no reference.
	local nearbyOk, nearbyShapes = pcall( function()
		return sm.shape.shapesInSphere( playerPosition, SL_MAP_ORIENTATION_RADIUS )
	end )
	if nearbyOk and type( nearbyShapes ) == "table" then
		search.NearbyShapeCount = #nearbyShapes
		for _, shape in ipairs( nearbyShapes ) do inspectShape( shape, "NEARBY SHAPE" ) end
	end
	if #records == 0 then
		local world = character:getWorld()
		local bodiesOk, bodies = pcall( function() return sm.body.getAllBodies( world ) end )
		if bodiesOk and type( bodies ) == "table" then
			search.LoadedBodyCount = #bodies
			for _, body in ipairs( bodies ) do
				local shapes = body:getShapes()
				search.LoadedShapeCount = search.LoadedShapeCount + #shapes
				for _, shape in ipairs( shapes ) do inspectShape( shape, "LOADED BODY" ) end
			end
		end
	end
	table.sort( records, function( a, b )
		if a.Name == b.Name then return a.ShapeId < b.ShapeId end
		return a.Name < b.Name
	end )
	local report = {
		Schema = 1,
		Tick = sm.game.getCurrentTick(),
		PlayerPosition = slMapVectorRecord( playerPosition ),
		PlayerCellX = cellX,
		PlayerCellY = cellY,
		SearchRadiusMeters = SL_MAP_ORIENTATION_RADIUS,
		Search = search,
		Records = records
	}
	local saved, failure = slMapSave( report, SL_MAP_ORIENTATION_PATH )
	if not saved then return false, "Orientation report write failed: " .. failure end
	if #records == 0 then
		return false, string.format(
			"No reference shape was found within %d meters (%d nearby shapes; %d loaded bodies; %d loaded shapes checked).",
			SL_MAP_ORIENTATION_RADIUS, search.NearbyShapeCount,
			search.LoadedBodyCount, search.LoadedShapeCount )
	end
	return true, string.format(
		"Captured %d authoritative reference rotation(s). The full axes are in the game log and orientation.json.",
		#records )
end

local function slMapCreationLine( record )
	local p, q = record.WorldPosition, record.WorldRotation
	local lp, lq = record.LocalPosition, record.LocalRotation
	return string.format(
		"CREATION SHAPE id=%s body=%s uuid=%s type=%s | world=(%.6f,%.6f,%.6f) q=(%.6f,%.6f,%.6f,%.6f) | local=(%.6f,%.6f,%.6f) q=(%.6f,%.6f,%.6f,%.6f) | error=%.8f axes=(%.8f,%.8f,%.8f)",
		record.ShapeId, record.BodyId, record.Uuid, record.ShapeType,
		p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
		lp.X, lp.Y, lp.Z, lq.X, lq.Y, lq.Z, lq.W,
		record.Recomposition.PositionError,
		record.Recomposition.AxisErrorX,
		record.Recomposition.AxisErrorY,
		record.Recomposition.AxisErrorZ )
end

local function slMapCreationResolveTarget( world, playerPosition, aim )
	if type( aim ) ~= "table" or type( aim.Position ) ~= "table" or
		type( aim.Uuid ) ~= "string" or aim.Uuid == "" then
		return nil, nil, "Aim directly at one of the bad pipe parts and run /slmaptest creation again."
	end
	local px, py, pz = tonumber( aim.Position.X ), tonumber( aim.Position.Y ),
		tonumber( aim.Position.Z )
	if not px or not py or not pz then
		return nil, nil, "The aimed shape position was incomplete. Aim at the pipe and retry."
	end
	local hintPosition = sm.vec3.new( px, py, pz )
	if ( hintPosition - playerPosition ):length() > SL_MAP_CREATION_HOST_RADIUS then
		return nil, nil, "The aimed shape is too far from the host for a safe capture."
	end
	local discovery = {
		Resolver = "",
		SpatialAvailable = false,
		SpatialFailure = "",
		LoadedBodyCount = 0,
		LoadedShapeCount = 0
	}
	local spatialOk, nearby = pcall( function()
		return sm.shape.shapesInSphere( playerPosition, SL_MAP_CREATION_HOST_RADIUS )
	end )
	discovery.SpatialAvailable = spatialOk and type( nearby ) == "table"
	if not discovery.SpatialAvailable then
		discovery.SpatialFailure = string.sub( tostring( nearby ), 1, 240 )
		nearby = {}
	end
	local function findMatches( shapes )
		local matches = {}
		for _, shape in ipairs( shapes ) do
		if shape and sm.exists( shape ) and tostring( shape:getShapeUuid() ) == aim.Uuid then
			local hintDistance = ( shape.worldPosition - hintPosition ):length()
			local hostDistance = ( shape.worldPosition - playerPosition ):length()
			if hintDistance <= SL_MAP_CREATION_HINT_TOLERANCE and
				hostDistance <= SL_MAP_CREATION_HOST_RADIUS then
				matches[#matches + 1] = {
					Shape = shape,
					HintDistance = hintDistance,
					IdMatch = tostring( shape:getId() ) == tostring( aim.ShapeId )
				}
			end
		end
		end
		return matches
	end
	local matches = findMatches( nearby )
	if discovery.SpatialAvailable and #matches > 0 then
		discovery.Resolver = "SPATIAL_SHAPE_QUERY"
	else
		local bodiesOk, loadedBodies = pcall( function()
			return sm.body.getAllBodies( world )
		end )
		if not bodiesOk or type( loadedBodies ) ~= "table" then
			return nil, nil,
				"The game could not enumerate loaded bodies in this world. Rejoin the world and retry.",
				discovery
		end
		discovery.Resolver = "LOADED_WORLD_BODIES"
		discovery.LoadedBodyCount = #loadedBodies
		local loadedShapes = {}
		for _, loadedBody in ipairs( loadedBodies ) do
			if loadedBody and sm.exists( loadedBody ) then
				local bodyShapes = slMapOptional( function() return loadedBody:getShapes() end, {} )
				if type( bodyShapes ) == "table" then
					for _, loadedShape in ipairs( bodyShapes ) do
						loadedShapes[#loadedShapes + 1] = loadedShape
					end
				end
			end
		end
		discovery.LoadedShapeCount = #loadedShapes
		matches = findMatches( loadedShapes )
	end
	table.sort( matches, function( a, b )
		if a.IdMatch ~= b.IdMatch then return a.IdMatch end
		if a.HintDistance == b.HintDistance then
			return tostring( a.Shape:getId() ) < tostring( b.Shape:getId() )
		end
		return a.HintDistance < b.HintDistance
	end )
	if #matches == 0 then
		return nil, nil, string.format(
			"The aimed pipe was not found among %d loaded bodies and %d shapes. Keep it loaded, aim at it, and retry.",
			discovery.LoadedBodyCount, discovery.LoadedShapeCount ), discovery
	end
	if #matches > 1 and not matches[1].IdMatch and
		math.abs( matches[1].HintDistance - matches[2].HintDistance ) < 0.01 then
		return nil, nil, "The aimed shape was ambiguous. Move closer, aim at one pipe part, and retry.", discovery
	end
	return matches[1].Shape, slMapRounded( matches[1].HintDistance ), "", discovery
end

local function slMapCreationBodyRecord( body )
	local rotation = body.worldRotation
	return {
		BodyId = tostring( body:getId() ),
		CreationId = tostring( slMapOptional( function() return body:getCreationId() end, "" ) ),
		Dynamic = not slMapOptional( function() return body:isStatic() end, false ),
		Mass = slMapRounded( slMapOptional( function() return body.mass end, 0 ) ),
		WorldPosition = slMapVectorRecord( body.worldPosition ),
		WorldRotation = slMapQuaternionRecord( rotation ),
		WorldAxes = slMapAxes( rotation ),
		CenterOfMass = slMapVectorRecord( slMapOptional(
			function() return body:getCenterOfMassPosition() end, body.worldPosition ) ),
		Shapes = {}
	}
end

local function slMapCreationShapeRecord( shape, body, selected )
	local bodyPosition, bodyRotation = body.worldPosition, body.worldRotation
	local worldPosition, worldRotation = shape.worldPosition, shape.worldRotation
	local inverseBodyRotation = bodyRotation:inverse()
	local derivedLocalPosition = inverseBodyRotation * ( worldPosition - bodyPosition )
	local derivedLocalRotation = inverseBodyRotation * worldRotation
	local localPosition = slMapOptional( function() return shape.localPosition end,
		derivedLocalPosition )
	local localRotation = slMapOptional( function() return shape.localRotation end,
		derivedLocalRotation )
	local recomposedPosition = bodyPosition + bodyRotation * localPosition
	local recomposedRotation = bodyRotation * localRotation
	local worldX = worldRotation * sm.vec3.new( 1, 0, 0 )
	local worldY = worldRotation * sm.vec3.new( 0, 1, 0 )
	local worldZ = worldRotation * sm.vec3.new( 0, 0, 1 )
	local recomposedX = recomposedRotation * sm.vec3.new( 1, 0, 0 )
	local recomposedY = recomposedRotation * sm.vec3.new( 0, 1, 0 )
	local recomposedZ = recomposedRotation * sm.vec3.new( 0, 0, 1 )
	local localX = localRotation * sm.vec3.new( 1, 0, 0 )
	local localY = localRotation * sm.vec3.new( 0, 1, 0 )
	local localZ = localRotation * sm.vec3.new( 0, 0, 1 )
	local derivedLocalX = derivedLocalRotation * sm.vec3.new( 1, 0, 0 )
	local derivedLocalY = derivedLocalRotation * sm.vec3.new( 0, 1, 0 )
	local derivedLocalZ = derivedLocalRotation * sm.vec3.new( 0, 0, 1 )
	local isBlock = slMapOptional( function() return shape.isBlock end, false ) == true
	local isWedge = slMapOptional( function() return shape.isWedge end, false ) == true
	local color = slMapOptional( function() return shape:getColor():getHexStr() end, "" )
	local stackedItem = slMapOptional( function() return tostring( shape.stackedItem ) end, "" )
	if stackedItem == "nil" then stackedItem = "" end
	return {
		Selected = selected == true,
		ShapeId = tostring( shape:getId() ),
		BodyId = tostring( body:getId() ),
		Uuid = tostring( shape:getShapeUuid() ),
		ShapeType = isWedge and "WEDGE" or isBlock and "BLOCK" or "PART",
		IsBlock = isBlock,
		IsWedge = isWedge,
		Color = color,
		BoundingBox = slMapVectorRecord( shape:getBoundingBox() ),
		StackedAmount = tonumber( slMapOptional( function() return shape.stackedAmount end, 0 ) ) or 0,
		StackedItem = stackedItem,
		LocalPosition = slMapVectorRecord( localPosition ),
		LocalRotation = slMapQuaternionRecord( localRotation ),
		LocalDerivation = {
			Position = slMapVectorRecord( derivedLocalPosition ),
			Rotation = slMapQuaternionRecord( derivedLocalRotation ),
			PositionError = slMapVectorDistance( localPosition, derivedLocalPosition ),
			AxisErrorX = slMapVectorDistance( localX, derivedLocalX ),
			AxisErrorY = slMapVectorDistance( localY, derivedLocalY ),
			AxisErrorZ = slMapVectorDistance( localZ, derivedLocalZ )
		},
		WorldPosition = slMapVectorRecord( worldPosition ),
		WorldRotation = slMapQuaternionRecord( worldRotation ),
		WorldAxes = {
			X = slMapVectorRecord( worldX ),
			Y = slMapVectorRecord( worldY ),
			Z = slMapVectorRecord( worldZ )
		},
		Recomposition = {
			WorldPosition = slMapVectorRecord( recomposedPosition ),
			WorldRotation = slMapQuaternionRecord( recomposedRotation ),
			WorldAxes = {
				X = slMapVectorRecord( recomposedX ),
				Y = slMapVectorRecord( recomposedY ),
				Z = slMapVectorRecord( recomposedZ )
			},
			PositionError = slMapVectorDistance( worldPosition, recomposedPosition ),
			AxisErrorX = slMapVectorDistance( worldX, recomposedX ),
			AxisErrorY = slMapVectorDistance( worldY, recomposedY ),
			AxisErrorZ = slMapVectorDistance( worldZ, recomposedZ )
		}
	}
end

local function slMapCreationTransformProbe( self, player, aim )
	local character = player and player.character
	if not character or not sm.exists( character ) then
		return false, "The host character is unavailable. Load the Overworld first."
	end
	local playerPosition = character.worldPosition
	local target, hintDistance, failure, discovery = slMapCreationResolveTarget(
		character:getWorld(), playerPosition, aim )
	if not target then return false, failure end
	local body = target:getBody()
	if not body or not sm.exists( body ) then return false, "The aimed shape has no loaded body." end
	local bodies = slMapOptional( function() return body:getCreationBodies() end, { body } )
	if type( bodies ) ~= "table" or #bodies == 0 then bodies = { body } end
	if #bodies > SL_MAP_CREATION_MAX_BODIES then
		return false, string.format(
			"The aimed graph has %d bodies; the safe diagnostic limit is %d. Nothing was captured.",
			#bodies, SL_MAP_CREATION_MAX_BODIES )
	end
	table.sort( bodies, function( a, b ) return tostring( a:getId() ) < tostring( b:getId() ) end )
	local shapeCount = 0
	for _, creationBody in ipairs( bodies ) do
		local bodyShapes = creationBody:getShapes()
		shapeCount = shapeCount + #bodyShapes
	end
	if shapeCount > SL_MAP_CREATION_MAX_SHAPES then
		return false, string.format(
			"The aimed graph has %d shapes; the safe diagnostic limit is %d. Nothing was captured.",
			shapeCount, SL_MAP_CREATION_MAX_SHAPES )
	end
	local bodyRecords, allShapes, uuidCounts = {}, {}, {}
	local selectedId = tostring( target:getId() )
	for _, creationBody in ipairs( bodies ) do
		local bodyRecord = slMapCreationBodyRecord( creationBody )
		local bodyShapes = creationBody:getShapes()
		table.sort( bodyShapes, function( a, b ) return tostring( a:getId() ) < tostring( b:getId() ) end )
		for _, shape in ipairs( bodyShapes ) do
			local record = slMapCreationShapeRecord(
				shape, creationBody, tostring( shape:getId() ) == selectedId )
			bodyRecord.Shapes[#bodyRecord.Shapes + 1] = record
			allShapes[#allShapes + 1] = record
			uuidCounts[record.Uuid] = ( uuidCounts[record.Uuid] or 0 ) + 1
		end
		bodyRecords[#bodyRecords + 1] = bodyRecord
	end
	local uuidSummary = {}
	for uuid, count in pairs( uuidCounts ) do
		uuidSummary[#uuidSummary + 1] = { Uuid = uuid, Count = count }
	end
	table.sort( uuidSummary, function( a, b ) return a.Uuid < b.Uuid end )
	local joints = slMapOptional( function() return body:getCreationJoints() end, {} )
	local playerCellX = math.floor( playerPosition.x / 64 )
	local playerCellY = math.floor( playerPosition.y / 64 )
	local targetPosition = target.worldPosition
	local targetCellX = math.floor( targetPosition.x / 64 )
	local targetCellY = math.floor( targetPosition.y / 64 )
	local pairingChecks = {
		TargetCell = targetCellX == SL_MAP_CREATION_EXPECTED_CELL_X and
			targetCellY == SL_MAP_CREATION_EXPECTED_CELL_Y,
		BodyCount = #bodyRecords == SL_MAP_CREATION_EXPECTED_BODY_COUNT,
		ShapeCount = #allShapes == SL_MAP_CREATION_EXPECTED_SHAPE_COUNT,
		RepresentativeUuid = uuidCounts[SL_MAP_CREATION_EXPECTED_REPRESENTATIVE_UUID] ~= nil
	}
	pairingChecks.Matched = pairingChecks.TargetCell and pairingChecks.BodyCount and
		pairingChecks.ShapeCount and pairingChecks.RepresentativeUuid
	local report = {
		Schema = 1,
		Probe = "PHYSICAL_CREATION_TRANSFORM",
		RuntimeVersion = 6,
		Tick = sm.game.getCurrentTick(),
		ExpectedOfflineStableId = SL_MAP_CREATION_EXPECTED_STABLE_ID,
		ExpectedCell = { X = SL_MAP_CREATION_EXPECTED_CELL_X, Y = SL_MAP_CREATION_EXPECTED_CELL_Y },
		ExpectedOfflineBaseline = {
			SavedBodyId = SL_MAP_CREATION_EXPECTED_SAVED_BODY_ID,
			Position = { X = -1240, Y = -16, Z = 96 },
			BodyCount = SL_MAP_CREATION_EXPECTED_BODY_COUNT,
			ShapeCount = SL_MAP_CREATION_EXPECTED_SHAPE_COUNT,
			BlockCount = SL_MAP_CREATION_EXPECTED_BLOCK_COUNT,
			PartCount = SL_MAP_CREATION_EXPECTED_PART_COUNT,
			RepresentativeUuid = SL_MAP_CREATION_EXPECTED_REPRESENTATIVE_UUID
		},
		PlayerPosition = slMapVectorRecord( playerPosition ),
		PlayerCell = { X = playerCellX, Y = playerCellY },
		TargetCell = {
			X = targetCellX,
			Y = targetCellY
		},
		TargetSelection = {
			Method = "HOST_CROSSHAIR_SERVER_RESOLVED",
			Resolver = discovery and discovery.Resolver or "UNKNOWN",
			ShapeId = selectedId,
			Uuid = tostring( target:getShapeUuid() ),
			Position = slMapVectorRecord( targetPosition ),
			ClientServerPositionError = hintDistance,
			HostDistance = slMapRounded( ( targetPosition - playerPosition ):length() )
		},
		Discovery = discovery,
		CreationId = tostring( slMapOptional( function() return body:getCreationId() end, "" ) ),
		BodyCount = #bodyRecords,
		ShapeCount = #allShapes,
		JointCount = type( joints ) == "table" and #joints or 0,
		UuidCounts = uuidSummary,
		PairingChecks = pairingChecks,
		Bodies = bodyRecords,
		Safety = {
			HostOnly = true,
			ReadOnly = true,
			Truncated = false,
			MaxBodies = SL_MAP_CREATION_MAX_BODIES,
			MaxShapes = SL_MAP_CREATION_MAX_SHAPES
		}
	}
	local saved, saveFailure = slMapSave( report, SL_MAP_CREATION_PATH )
	if not saved then return false, "Creation transform report write failed: " .. saveFailure end
	slMapLog( string.format(
		"CREATION CAPTURE stable=%s targetCell=(%d,%d) creation=%s bodies=%d shapes=%d joints=%d selected=%s %s",
		SL_MAP_CREATION_EXPECTED_STABLE_ID, report.TargetCell.X, report.TargetCell.Y,
		report.CreationId, report.BodyCount, report.ShapeCount, report.JointCount,
		report.TargetSelection.ShapeId, report.TargetSelection.Uuid ) )
	for index = 1, math.min( #allShapes, SL_MAP_CREATION_LOG_SHAPES ) do
		slMapLog( slMapCreationLine( allShapes[index] ) )
	end
	if #allShapes > SL_MAP_CREATION_LOG_SHAPES then
		slMapLog( string.format( "CREATION SHAPES: %d additional records are in creation-transform.json.",
			#allShapes - SL_MAP_CREATION_LOG_SHAPES ) )
	end
	if not pairingChecks.Matched then
		return false, string.format(
			"Captured candidate did not match stable %s (cell=%s bodies=%s shapes=%s representative=%s). Aim at a pipe belonging to that creation and retry.",
			SL_MAP_CREATION_EXPECTED_STABLE_ID, tostring( pairingChecks.TargetCell ),
			tostring( pairingChecks.BodyCount ), tostring( pairingChecks.ShapeCount ),
			tostring( pairingChecks.RepresentativeUuid ) )
	end
	return true, string.format(
		"Captured %d bodies, %d shapes, and %d joints; stable %s matched. Full transforms are in creation-transform.json.",
		report.BodyCount, report.ShapeCount, report.JointCount,
		SL_MAP_CREATION_EXPECTED_STABLE_ID )
end

local function slMapValue( rows, y, x, fallback )
	local row = rows and rows[y]
	local value = row and row[x]
	if value == nil then return fallback end
	return value
end

local function slMapCorner( terrain, x, y )
	return {
		Elevation = tonumber( slMapValue( terrain.elevation, y, x, 0 ) ) or 0,
		CliffLevel = tonumber( slMapValue( terrain.cliffLevel, y, x, 0 ) ) or 0
	}
end

local function slMapProfileKey( uuid, offsetX, offsetY )
	return tostring( uuid ) .. ":" .. tostring( offsetX ) .. ":" .. tostring( offsetY )
end

local function slMapEnsureProfile( state, uid, offsetX, offsetY )
	local key = slMapProfileKey( uid, offsetX, offsetY )
	if not state.profileByKey[key] then
		local profile = state.surfaceCache[key]
		if not profile then return nil end
		state.profileByKey[key] = profile
		state.profiles[#state.profiles + 1] = profile
	end
	return key
end

local function slMapCell( state, x, y )
	local terrain = state.terrain
	local uid = slMapValue( terrain.uid, y, x, nil )
	if uid == nil then return nil, "missing tile UUID" end
	local uuid = tostring( uid )
	if uuid == "nil" or uuid == "00000000-0000-0000-0000-000000000000" then
		return nil, "invalid tile UUID"
	end
	local offsetX = tonumber( slMapValue( terrain.xOffset, y, x, 0 ) ) or 0
	local offsetY = tonumber( slMapValue( terrain.yOffset, y, x, 0 ) ) or 0
	local surfaceRef = slMapEnsureProfile( state, uid, offsetX, offsetY )
	if not surfaceRef then
		return nil, "the terrain-context cache is missing surface profile " ..
			slMapProfileKey( uid, offsetX, offsetY )
	end
	return {
		X = x, Y = y, TileUuid = uuid, OffsetX = offsetX,
		OffsetY = offsetY,
		Rotation = tonumber( slMapValue( terrain.rotation, y, x, 0 ) ) or 0,
		Flags = tonumber( slMapValue( terrain.flags, y, x, 0 ) ) or 0,
		GroupId = tonumber( slMapValue( terrain.groupId, y, x, 0 ) ) or 0,
		SouthWest = slMapCorner( terrain, x, y ),
		SouthEast = slMapCorner( terrain, x + 1, y ),
		NorthWest = slMapCorner( terrain, x, y + 1 ),
		NorthEast = slMapCorner( terrain, x + 1, y + 1 ),
		SurfaceChunkRef = surfaceRef
	}
end

local function slMapProgress( state, status, message )
	local cellPart = state.completed or 0
	local surfacePart = state.completedSurfaceSamples or 0
	local percent = 0
	if state.phase == "CELLS" then
		percent = math.floor( cellPart * 20 / math.max( 1, state.total or 0 ) )
	elseif ( state.totalSurfaceSamples or 0 ) > 0 then
		percent = 20 + math.floor( surfacePart * 80 / state.totalSurfaceSamples )
	end
	if status == "COMPLETE" then percent = 100 end
	local progress = {
		SchemaVersion = SL_MAP_SCHEMA, RequestId = state.requestId or "",
		Generation = state.generation or "", State = status,
		Message = message or "", CompletedCells = cellPart,
		TotalCells = state.total or 0, SurfaceProfileCount = #state.profiles,
		CompletedSurfaceSamples = surfacePart,
		TotalSurfaceSamples = state.totalSurfaceSamples or 0,
		Percent = math.max( 0, math.min( 100, percent ) ),
		GameTick = sm.game.getCurrentTick()
	}
	slMapSave( progress, SL_MAP_ROOT .. "progress.json" )
end

local function slMapFinishFailure( self, state, message )
	state.failed = true
	state.failure = tostring( message )
	slMapProgress( state, "FAILED", state.failure )
	self.sv.slMapLinkResult = "FAILED: " .. state.failure
	self.sv.slMapLinkExport = nil
	slMapLog( self.sv.slMapLinkResult )
end

local function slMapLoadTerrain( self )
	if not self.sv.saved or not self.sv.saved.overworld then
		return nil, nil, "Load a Survival world before exporting terrain."
	end
	local worldId = tonumber( self.sv.saved.overworld.id )
	if not worldId then return nil, nil, "The Overworld ID is unavailable." end
	local loaded, terrain = pcall( function() return sm.storage.loadTerrainData( worldId ) end )
	if not loaded then return nil, nil, "Terrain loading failed: " .. tostring( terrain ) end
	if terrain and not ( terrain.uid and terrain.rotation and terrain.elevation ) then terrain = terrain[2] end
	if not terrain or not terrain.bounds or not terrain.uid or not terrain.rotation or
		not terrain.elevation or not terrain.cliffLevel then
		return nil, nil, "The game returned unsupported Overworld terrain data."
	end
	return worldId, terrain, ""
end

local function slMapProfileValid( profile )
	local count = SL_MAP_SURFACE_RESOLUTION * SL_MAP_SURFACE_RESOLUTION
	return type( profile ) == "table" and type( profile.Id ) == "string" and
		type( profile.TileUuid ) == "string" and
		tonumber( profile.Resolution ) == SL_MAP_SURFACE_RESOLUTION and
		type( profile.DetailHeights ) == "table" and #profile.DetailHeights == count and
		type( profile.Colors ) == "table" and #profile.Colors == count and
		type( profile.MaterialWeights0 ) == "table" and #profile.MaterialWeights0 == count and
		type( profile.MaterialWeights1 ) == "table" and #profile.MaterialWeights1 == count
end

local function slMapLoadSurfaceCache( worldId )
	local index = slMapOpen( SL_MAP_ROOT .. "surface-cache-index.json" )
	if not index then
		return nil, nil, "Surface cache is not ready. Close Scrap Mechanic, update Map Link, then reload this world once."
	end
	if tonumber( index.SchemaVersion ) ~= SL_MAP_CACHE_SCHEMA or
		tonumber( index.CacheVersion ) ~= SL_MAP_CACHE_VERSION or
		tostring( index.State ) ~= "COMPLETE" or
		tonumber( index.WorldId ) ~= tonumber( worldId ) or
		tonumber( index.Resolution ) ~= SL_MAP_SURFACE_RESOLUTION or
		type( index.Chunks ) ~= "table" then
		return nil, nil, "The sampled surface cache belongs to another world or Map Link version. Reload this world once."
	end
	local lookup, ordered = {}, {}
	for expectedIndex, reference in ipairs( index.Chunks ) do
		local chunk = slMapOpen( SL_MAP_ROOT .. tostring( reference.File ) )
		if not chunk or tonumber( chunk.SchemaVersion ) ~= SL_MAP_CACHE_SCHEMA or
			tonumber( chunk.CacheVersion ) ~= SL_MAP_CACHE_VERSION or
			tonumber( chunk.WorldId ) ~= tonumber( worldId ) or
			tostring( chunk.CatalogSignature ) ~= tostring( index.CatalogSignature ) or
			tonumber( chunk.Index ) ~= expectedIndex - 1 or type( chunk.Profiles ) ~= "table" or
			#chunk.Profiles ~= tonumber( reference.ProfileCount ) then
			return nil, nil, "Sampled surface cache chunk " .. expectedIndex .. " is incomplete. Reload this world once."
		end
		for _, profile in ipairs( chunk.Profiles ) do
			if not slMapProfileValid( profile ) or lookup[profile.Id] then
				return nil, nil, "The sampled surface cache contains an invalid or duplicate profile."
			end
			lookup[profile.Id] = profile
			ordered[#ordered + 1] = profile
		end
	end
	if #ordered ~= tonumber( index.ProfileCount ) or
		#ordered * SL_MAP_SURFACE_RESOLUTION * SL_MAP_SURFACE_RESOLUTION ~=
			tonumber( index.SampleCount ) then
		return nil, nil, "The sampled surface cache count does not match its committed index."
	end
	return lookup, index, ""
end

local function slMapSurfaceProbe( terrain, worldId, cache, index )
	local failure = ""
	if not cache then cache, index, failure = slMapLoadSurfaceCache( worldId ) end
	if not cache then return false, failure end
	local padding = tonumber( terrain.padding ) or 0
	for y = tonumber( terrain.bounds.yMin ) + padding,
		tonumber( terrain.bounds.yMax ) - padding do
		for x = tonumber( terrain.bounds.xMin ) + padding,
			tonumber( terrain.bounds.xMax ) - padding do
			local uid = slMapValue( terrain.uid, y, x, nil )
			local ox = tonumber( slMapValue( terrain.xOffset, y, x, 0 ) ) or 0
			local oy = tonumber( slMapValue( terrain.yOffset, y, x, 0 ) ) or 0
			if uid == nil or not cache[slMapProfileKey( uid, ox, oy )] then
				return false, "The sampled surface cache does not cover every playable cell. Reload this world once."
			end
		end
	end
	return true, tostring( index.ProfileCount ) .. " terrain-context surface profiles are ready"
end

local function slMapBegin( self, requestId )
	if self.sv.slMapLinkExport then return false, "An export is already running." end
	local worldId, terrain, failure = slMapLoadTerrain( self )
	if not terrain then return false, failure end
	local surfaceCache, surfaceIndex, cacheFailure = slMapLoadSurfaceCache( worldId )
	if not surfaceCache then return false, cacheFailure end
	local probeOk, probeFailure = slMapSurfaceProbe(
		terrain, worldId, surfaceCache, surfaceIndex )
	if not probeOk then return false, "Surface probe failed: " .. tostring( probeFailure ) end
	local padding = tonumber( terrain.padding ) or 0
	local raw = {
		XMin = tonumber( terrain.bounds.xMin ), XMax = tonumber( terrain.bounds.xMax ),
		YMin = tonumber( terrain.bounds.yMin ), YMax = tonumber( terrain.bounds.yMax )
	}
	if not raw.XMin or not raw.XMax or not raw.YMin or not raw.YMax then
		return false, "Terrain bounds are incomplete."
	end
	local bounds = {
		XMin = raw.XMin + padding, XMax = raw.XMax - padding,
		YMin = raw.YMin + padding, YMax = raw.YMax - padding
	}
	local width = bounds.XMax - bounds.XMin + 1
	local height = bounds.YMax - bounds.YMin + 1
	if width ~= 128 or height ~= 96 then
		return false, "Unexpected playable Overworld dimensions: " .. width .. "x" .. height
	end
	local latest = slMapOpen( SL_MAP_ROOT .. "latest.json" )
	local bank = latest and latest.Bank == "A" and "B" or "A"
	local generation = "surface_" .. tostring( sm.game.getCurrentTick() ) .. "_" .. bank
	self.sv.slMapLinkExport = {
		requestId = tostring( requestId ), generation = generation, bank = bank,
		terrain = terrain, worldId = worldId, padding = padding, rawBounds = raw,
		bounds = bounds, width = width, height = height, total = width * height,
		completed = 0, x = bounds.XMin, y = bounds.YMin, phase = "CELLS",
		cellChunkIndex = 0, cellRows = {}, cellChunks = {},
		surfaceChunkIndex = 0, surfaceRows = {}, surfaceChunks = {},
		profiles = {}, profileByKey = {}, profileIndex = 1,
		surfaceCache = surfaceCache, surfaceCacheIndex = surfaceIndex,
		completedSurfaceSamples = 0, totalSurfaceSamples = 0,
		startedTick = sm.game.getCurrentTick(),
		seed = tonumber( self.sv.saved.data and self.sv.saved.data.seed ) or
			tonumber( terrain.seed ) or 0
	}
	slMapProgress( self.sv.slMapLinkExport, "EXPORTING", "Reading exact Overworld terrain cells." )
	slMapLog( "started " .. generation .. " for request " .. tostring( requestId ) )
	return true, ""
end

local function slMapWriteCellChunk( state )
	if #state.cellRows == 0 then return true, "" end
	local index = state.cellChunkIndex
	local file = state.bank .. "-cell-" .. string.format( "%02d", index ) .. ".json"
	local chunk = {
		SchemaVersion = SL_MAP_SCHEMA, Generation = state.generation,
		Index = index, Complete = true, RowCount = #state.cellRows, Cells = state.cellRows
	}
	local ok, failure = slMapSave( chunk, SL_MAP_ROOT .. file )
	if not ok then return false, failure end
	state.cellChunks[#state.cellChunks + 1] = { File = file, Index = index, RowCount = #state.cellRows }
	state.cellChunkIndex = index + 1
	state.cellRows = {}
	return true, ""
end

local function slMapPublicProfile( profile )
	return {
		Id = profile.Id, TileUuid = profile.TileUuid,
		OffsetX = profile.OffsetX, OffsetY = profile.OffsetY,
		Resolution = profile.Resolution, DetailHeights = profile.DetailHeights,
		Colors = profile.Colors, MaterialWeights0 = profile.MaterialWeights0,
		MaterialWeights1 = profile.MaterialWeights1
	}
end

local function slMapWriteSurfaceChunk( state )
	if #state.surfaceRows == 0 then return true, "" end
	local index = state.surfaceChunkIndex
	local file = state.bank .. "-surface-" .. string.format( "%02d", index ) .. ".json"
	local chunk = {
		SchemaVersion = SL_MAP_SCHEMA, Generation = state.generation,
		Index = index, Complete = true, ProfileCount = #state.surfaceRows,
		Profiles = state.surfaceRows
	}
	local ok, failure = slMapSave( chunk, SL_MAP_ROOT .. file )
	if not ok then return false, failure end
	state.surfaceChunks[#state.surfaceChunks + 1] = {
		File = file, Index = index, ProfileCount = #state.surfaceRows
	}
	state.surfaceChunkIndex = index + 1
	state.surfaceRows = {}
	return true, ""
end

local function slMapCommit( self, state )
	local manifest = {
		SchemaVersion = SL_MAP_SCHEMA, ExporterVersion = 3, State = "COMPLETE",
		IntegrityMode = "COMMIT_LAST_COUNTS",
		Generation = state.generation, RequestId = state.requestId, Bank = state.bank,
		WorldId = state.worldId, Seed = state.seed, CellSize = 64,
		Padding = state.padding, RawBounds = state.rawBounds, Bounds = state.bounds,
		Width = state.width, Height = state.height, CellCount = state.completed,
		ChunkCount = #state.cellChunks, Chunks = state.cellChunks,
		SurfaceProfileCount = #state.profiles,
		SurfaceSampleResolution = SL_MAP_SURFACE_RESOLUTION,
		SurfaceChunkCount = #state.surfaceChunks, SurfaceChunks = state.surfaceChunks,
		GameTick = sm.game.getCurrentTick(),
		DurationTicks = sm.game.getCurrentTick() - state.startedTick
	}
	local manifestFile = state.bank .. "-manifest.json"
	local ok, failure = slMapSave( manifest, SL_MAP_ROOT .. manifestFile )
	if not ok then return false, failure end
	local latest = {
		SchemaVersion = SL_MAP_SCHEMA, State = "COMPLETE",
		Generation = state.generation, RequestId = state.requestId,
		Bank = state.bank, Manifest = manifestFile, CellCount = state.completed,
		SurfaceProfileCount = #state.profiles, GameTick = manifest.GameTick
	}
	ok, failure = slMapSave( latest, SL_MAP_ROOT .. "latest.json" )
	if not ok then return false, failure end
	slMapProgress( state, "COMPLETE", "Sampled Overworld terrain export is ready." )
	self.sv.slMapLinkResult = string.format(
		"PASS: %d cells and %d sampled surfaces (%d ticks).",
		state.completed, #state.profiles, manifest.DurationTicks )
	slMapLog( self.sv.slMapLinkResult )
	return true, ""
end

local function slMapAdvanceCells( self, state )
	for _ = 1, SL_MAP_CELLS_PER_TICK do
		if state.completed >= state.total then break end
		local cell, failure = slMapCell( state, state.x, state.y )
		if not cell then slMapFinishFailure( self, state, failure ); return end
		state.cellRows[#state.cellRows + 1] = cell
		state.completed = state.completed + 1
		state.x = state.x + 1
		if state.x > state.bounds.XMax then state.x, state.y = state.bounds.XMin, state.y + 1 end
		if #state.cellRows >= SL_MAP_CELL_CHUNK_SIZE then
			local ok, writeFailure = slMapWriteCellChunk( state )
			if not ok then slMapFinishFailure( self, state, writeFailure ); return end
			slMapProgress( state, "EXPORTING", "Writing terrain layout chunk " .. state.cellChunkIndex .. "." )
		end
	end
	if state.completed >= state.total then
		local ok, failure = slMapWriteCellChunk( state )
		if not ok then slMapFinishFailure( self, state, failure ); return end
		state.totalSurfaceSamples = #state.profiles * SL_MAP_SURFACE_RESOLUTION * SL_MAP_SURFACE_RESOLUTION
		state.phase = "SURFACE"
		slMapProgress( state, "PACKAGING SURFACE", "Packaging the verified terrain-context surface cache." )
	end
end

local function slMapAdvanceSurface( self, state )
	local budget = SL_MAP_PROFILES_PER_TICK
	while budget > 0 and state.profileIndex <= #state.profiles do
		local profile = state.profiles[state.profileIndex]
		state.surfaceRows[#state.surfaceRows + 1] = slMapPublicProfile( profile )
		state.completedSurfaceSamples = state.completedSurfaceSamples +
			SL_MAP_SURFACE_RESOLUTION * SL_MAP_SURFACE_RESOLUTION
		budget = budget - 1
		state.profileIndex = state.profileIndex + 1
		if #state.surfaceRows >= SL_MAP_SURFACE_CHUNK_SIZE then
			local writeOk, writeFailure = slMapWriteSurfaceChunk( state )
			if not writeOk then slMapFinishFailure( self, state, writeFailure ); return end
			slMapProgress( state, "PACKAGING SURFACE",
				"Writing cached surface chunk " .. state.surfaceChunkIndex .. "." )
		end
	end
	if state.profileIndex > #state.profiles then
		local ok, failure = slMapWriteSurfaceChunk( state )
		if ok then ok, failure = slMapCommit( self, state ) end
		if not ok then slMapFinishFailure( self, state, failure ); return end
		self.sv.slMapLinkExport = nil
	elseif state.profileIndex % 256 == 1 then
		slMapProgress( state, "PACKAGING SURFACE", "Packaging sampled terrain materials." )
	end
end

local function slMapAdvance( self )
	local state = self.sv.slMapLinkExport
	if not state then return end
	if state.phase == "CELLS" then slMapAdvanceCells( self, state )
	else slMapAdvanceSurface( self, state ) end
end

function SurvivalGame.sv_slMapLinkCommand( self, request, player )
	if not slMapHost( player ) then
		slMapMessage( self, player, "Only the host can run Map Link diagnostics." )
		return
	end
	local action = request and request.action or "results"
	if action == "results" or action == "status" then
		slMapMessage( self, player, self.sv.slMapLinkResult or
			"Map Link is ready. Aim at a physical part and use /slmaptest creation." )
		return
	end
	if action == "probe" then
		local _, terrain, failure = slMapLoadTerrain( self )
		if not terrain then slMapMessage( self, player, "FAILED: " .. failure ); return end
		local worldId = tonumber( self.sv.saved.overworld.id )
		local ok, probeFailure = slMapSurfaceProbe( terrain, worldId )
		self.sv.slMapLinkResult = ok
			and "PASS: " .. tostring( probeFailure ) .. "."
			or "FAILED: " .. tostring( probeFailure )
		slMapMessage( self, player, self.sv.slMapLinkResult )
		return
	end
	if action == "orientation" then
		local ok, message = slMapOrientationProbe( self, player )
		self.sv.slMapLinkResult = ( ok and "PASS: " or "FAILED: " ) .. message
		slMapMessage( self, player, self.sv.slMapLinkResult )
		return
	end
	if action == "creation" then
		local ok, message = slMapCreationTransformProbe( self, player, request and request.aim )
		self.sv.slMapLinkResult = ( ok and "PASS: " or "FAILED: " ) .. message
		slMapMessage( self, player, self.sv.slMapLinkResult )
		return
	end
	if action == "cancel" then
		local state = self.sv.slMapLinkExport
		if state then
			slMapProgress( state, "CANCELLED", "The export was cancelled before commit." )
			self.sv.slMapLinkExport = nil
			self.sv.slMapLinkResult = "CANCELLED: no incomplete terrain generation was accepted."
			slMapMessage( self, player, self.sv.slMapLinkResult )
		else slMapMessage( self, player, "No terrain export is running." ) end
		return
	end
	if action ~= "export" then
		slMapMessage( self, player,
			"Use /slmaptest probe, /slmaptest orientation, /slmaptest creation, /slmaptest export, /slmaptest cancel, or /slmaptest results." )
		return
	end
	local requestId = "command_" .. tostring( sm.game.getCurrentTick() )
	local ok, failure = slMapBegin( self, requestId )
	if ok then slMapMessage( self, player, "Verified Overworld surface export started." )
	else slMapMessage( self, player, "FAILED: " .. tostring( failure ) ) end
end

function SurvivalGame.cl_slMapLinkMessage( self, message )
	sm.gui.chatMessage( "#63d8ef" .. SL_MAP_PREFIX .. tostring( message ) )
end

local SL_MAP_SERVER_CREATE = SurvivalGame.server_onCreate
function SurvivalGame.server_onCreate( self )
	SL_MAP_SERVER_CREATE( self )
	self.sv.slMapLinkExport = nil
	self.sv.slMapLinkResult = "Map Link v6 ready. Aim at a physical part and use /slmaptest creation."
end

local SL_MAP_FIXED_UPDATE = SurvivalGame.server_onFixedUpdate
function SurvivalGame.server_onFixedUpdate( self, timeStep )
	SL_MAP_FIXED_UPDATE( self, timeStep )
	if self.sv.slMapLinkExport then slMapAdvance( self ) end
end

local SL_MAP_CLIENT_CREATE = SurvivalGame.client_onCreate
function SurvivalGame.client_onCreate( self )
	SL_MAP_CLIENT_CREATE( self )
	sm.game.bindChatCommand( "/slmaptest", {
		{ "string", "action", true, { "probe", "orientation", "creation", "export", "cancel", "results", "status" } }
	}, "cl_onChatCommand", "ScrapLab sampled Overworld terrain export" )
end

local SL_MAP_CHAT = SurvivalGame.cl_onChatCommand
function SurvivalGame.cl_onChatCommand( self, params )
	if params[1] == "/slmaptest" then
		local action = params[2] or "results"
		local request = { action = action }
		if action == "creation" then request.aim = slMapCreationAimHint() end
		self.network:sendToServer( "sv_slMapLinkCommand", request )
		return
	end
	SL_MAP_CHAT( self, params )
end

slMapLog( "runtime v6 ready: aim at a physical part and use /slmaptest creation" )
