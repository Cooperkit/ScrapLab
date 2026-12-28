-- ScrapLab World Map terrain-context bridge v1.
--
-- sm.terrainTile surface functions are intentionally available only inside a
-- terrain generator VM. This owned bridge runs there, samples each unique
-- Overworld tile/offset profile once, and commits a read-only cache for the
-- SurvivalGame-side Map Link exporter. It never loads cells or changes terrain.

local SL_MAP_CACHE_ROOT = "$SURVIVAL_DATA/ScrapLab/MapLink/Exchange/"
local SL_MAP_CACHE_SCHEMA = 1
local SL_MAP_CACHE_VERSION = 1
local SL_MAP_CACHE_RESOLUTION = 9
local SL_MAP_CACHE_CHUNK_SIZE = 32
local SL_MAP_CACHE_PREFIX = "[ScrapLab Map Terrain] "

local function slTerrainLog( message )
	sm.log.info( SL_MAP_CACHE_PREFIX .. tostring( message ) )
end

local function slTerrainOpen( path )
	local ok, value = pcall( function() return sm.json.open( path ) end )
	if ok and type( value ) == "table" then return value end
	return nil
end

local function slTerrainSave( value, path )
	local ok, failure = pcall( function() sm.json.save( value, path ) end )
	if not ok then return false, tostring( failure ) end
	if not slTerrainOpen( path ) then return false, "write read-back failed" end
	return true, ""
end

local function slTerrainValue( rows, y, x, fallback )
	local row = rows and rows[y]
	local value = row and row[x]
	if value == nil then return fallback end
	return value
end

local function slTerrainProfileKey( uid, offsetX, offsetY )
	return tostring( uid ) .. ":" .. tostring( offsetX ) .. ":" .. tostring( offsetY )
end

local function slTerrainHashString( hash, text )
	for i = 1, #text do hash = ( hash * 131 + string.byte( text, i ) ) % 2147483647 end
	return hash
end

local function slTerrainCatalog( terrain )
	local padding = tonumber( terrain.padding ) or 0
	local bounds = terrain.bounds
	if not bounds then return nil, nil, "terrain bounds are unavailable" end
	local xMin = tonumber( bounds.xMin ) + padding
	local xMax = tonumber( bounds.xMax ) - padding
	local yMin = tonumber( bounds.yMin ) + padding
	local yMax = tonumber( bounds.yMax ) - padding
	if xMax - xMin + 1 ~= 128 or yMax - yMin + 1 ~= 96 then
		return nil, nil, "unexpected playable Overworld dimensions"
	end
	local profiles, seen, signature = {}, {}, 216613626
	for y = yMin, yMax do
		for x = xMin, xMax do
			local uid = slTerrainValue( terrain.uid, y, x, nil )
			if uid == nil or uid:isNil() then return nil, nil, "a playable tile UUID is missing" end
			local offsetX = tonumber( slTerrainValue( terrain.xOffset, y, x, 0 ) ) or 0
			local offsetY = tonumber( slTerrainValue( terrain.yOffset, y, x, 0 ) ) or 0
			local key = slTerrainProfileKey( uid, offsetX, offsetY )
			if not seen[key] then
				seen[key] = true
				profiles[#profiles + 1] = {
					Id = key, TileUuid = tostring( uid ), OffsetX = offsetX,
					OffsetY = offsetY, uid = uid
				}
				signature = slTerrainHashString( signature, key )
			end
		end
	end
	return profiles, tostring( signature ) .. ":" .. tostring( #profiles ), ""
end

local function slTerrainClampByte( value )
	value = tonumber( value ) or 0
	if value < 0 then value = 0 elseif value > 1 then value = 1 end
	return math.floor( value * 255 + 0.5 )
end

local function slTerrainPackFour( a, b, c, d )
	return slTerrainClampByte( a ) + slTerrainClampByte( b ) * 256 +
		slTerrainClampByte( c ) * 65536 + slTerrainClampByte( d ) * 16777216
end

local function slTerrainSampleProfile( profile )
	local heights, colors, weights0, weights1 = {}, {}, {}, {}
	for sy = 0, SL_MAP_CACHE_RESOLUTION - 1 do
		for sx = 0, SL_MAP_CACHE_RESOLUTION - 1 do
			local rx = sx * 64 / ( SL_MAP_CACHE_RESOLUTION - 1 )
			local ry = sy * 64 / ( SL_MAP_CACHE_RESOLUTION - 1 )
			local height = { pcall( function()
				return sm.terrainTile.getHeightAt(
					profile.uid, profile.OffsetX, profile.OffsetY, 0, rx, ry )
			end ) }
			if not height[1] or type( height[2] ) ~= "number" or
				height[2] ~= height[2] or math.abs( height[2] ) > 4096 then
				return nil, "height sampling failed for " .. profile.Id .. ": " .. tostring( height[2] )
			end
			local color = { pcall( function()
				return sm.terrainTile.getColorAt(
					profile.uid, profile.OffsetX, profile.OffsetY, 0, rx, ry )
			end ) }
			if not color[1] or type( color[2] ) ~= "number" or
				type( color[3] ) ~= "number" or type( color[4] ) ~= "number" then
				return nil, "color sampling failed for " .. profile.Id .. ": " .. tostring( color[2] )
			end
			local material = { pcall( function()
				return sm.terrainTile.getMaterialAt(
					profile.uid, profile.OffsetX, profile.OffsetY, 0, rx, ry )
			end ) }
			if not material[1] then
				return nil, "material sampling failed for " .. profile.Id .. ": " .. tostring( material[2] )
			end
			heights[#heights + 1] = math.floor( height[2] * 1000 + 0.5 ) / 1000
			colors[#colors + 1] = slTerrainClampByte( color[2] ) * 65536 +
				slTerrainClampByte( color[3] ) * 256 + slTerrainClampByte( color[4] )
			weights0[#weights0 + 1] = slTerrainPackFour(
				material[2], material[3], material[4], material[5] )
			weights1[#weights1 + 1] = slTerrainPackFour(
				material[6], material[7], material[8], material[9] )
		end
	end
	return {
		Id = profile.Id, TileUuid = profile.TileUuid,
		OffsetX = profile.OffsetX, OffsetY = profile.OffsetY,
		Resolution = SL_MAP_CACHE_RESOLUTION, DetailHeights = heights,
		Colors = colors, MaterialWeights0 = weights0, MaterialWeights1 = weights1
	}, ""
end

local function slTerrainCacheValid( index, worldId, signature, profileCount )
	if not index or tonumber( index.SchemaVersion ) ~= SL_MAP_CACHE_SCHEMA or
		tonumber( index.CacheVersion ) ~= SL_MAP_CACHE_VERSION or
		tonumber( index.WorldId ) ~= tonumber( worldId ) or
		tostring( index.CatalogSignature ) ~= signature or
		tonumber( index.ProfileCount ) ~= profileCount or
		tonumber( index.Resolution ) ~= SL_MAP_CACHE_RESOLUTION or
		type( index.Chunks ) ~= "table" then return false end
	local count = 0
	for _, reference in ipairs( index.Chunks ) do
		local chunk = slTerrainOpen( SL_MAP_CACHE_ROOT .. tostring( reference.File ) )
		if not chunk or tonumber( chunk.SchemaVersion ) ~= SL_MAP_CACHE_SCHEMA or
			tostring( chunk.CatalogSignature ) ~= signature or
			type( chunk.Profiles ) ~= "table" or
			#chunk.Profiles ~= tonumber( reference.ProfileCount ) then return false end
		count = count + #chunk.Profiles
	end
	return count == profileCount
end

local function slTerrainBuildSurfaceCache()
	if g_generatorIndex ~= 0 or not sm.isHost then return end
	if not g_world or not g_cellData then return end
	if not sm.terrainTile or type( sm.terrainTile.getHeightAt ) ~= "function" or
		type( sm.terrainTile.getColorAt ) ~= "function" or
		type( sm.terrainTile.getMaterialAt ) ~= "function" then
		error( "terrain surface APIs are unavailable inside the terrain generator" )
	end
	local profiles, signature, failure = slTerrainCatalog( g_cellData )
	if not profiles then error( failure ) end
	local worldId = tonumber( g_world.id )
	local existing = slTerrainOpen( SL_MAP_CACHE_ROOT .. "surface-cache-index.json" )
	if slTerrainCacheValid( existing, worldId, signature, #profiles ) then
		slTerrainLog( "reused " .. #profiles .. " sampled surface profiles for world " .. worldId )
		return
	end
	slTerrainSave( {
		SchemaVersion = SL_MAP_CACHE_SCHEMA, CacheVersion = SL_MAP_CACHE_VERSION,
		State = "BUILDING", WorldId = worldId, CatalogSignature = signature,
		ProfileCount = #profiles, Resolution = SL_MAP_CACHE_RESOLUTION
	}, SL_MAP_CACHE_ROOT .. "surface-cache-status.json" )
	local chunks, rows, chunkIndex = {}, {}, 0
	for index, profile in ipairs( profiles ) do
		local sampled, sampleFailure = slTerrainSampleProfile( profile )
		if not sampled then error( sampleFailure ) end
		rows[#rows + 1] = sampled
		if #rows >= SL_MAP_CACHE_CHUNK_SIZE or index == #profiles then
			local file = "surface-cache-" .. string.format( "%03d", chunkIndex ) .. ".json"
			local ok, writeFailure = slTerrainSave( {
				SchemaVersion = SL_MAP_CACHE_SCHEMA, CacheVersion = SL_MAP_CACHE_VERSION,
				WorldId = worldId, CatalogSignature = signature, Index = chunkIndex,
				ProfileCount = #rows, Profiles = rows
			}, SL_MAP_CACHE_ROOT .. file )
			if not ok then error( writeFailure ) end
			chunks[#chunks + 1] = { File = file, Index = chunkIndex, ProfileCount = #rows }
			rows, chunkIndex = {}, chunkIndex + 1
		end
	end
	local committed = {
		SchemaVersion = SL_MAP_CACHE_SCHEMA, CacheVersion = SL_MAP_CACHE_VERSION,
		State = "COMPLETE", WorldId = worldId,
		Seed = tonumber( g_cellData.seed ) or 0,
		CatalogSignature = signature, ProfileCount = #profiles,
		Resolution = SL_MAP_CACHE_RESOLUTION, SampleCount = #profiles *
			SL_MAP_CACHE_RESOLUTION * SL_MAP_CACHE_RESOLUTION,
		ChunkCount = #chunks, Chunks = chunks
	}
	local ok, writeFailure = slTerrainSave(
		committed, SL_MAP_CACHE_ROOT .. "surface-cache-index.json" )
	if not ok then error( writeFailure ) end
	slTerrainSave( committed, SL_MAP_CACHE_ROOT .. "surface-cache-status.json" )
	slTerrainLog( "committed " .. #profiles .. " sampled surface profiles for world " .. worldId )
end

local function slTerrainTryBuildCache()
	local ok, failure = pcall( slTerrainBuildSurfaceCache )
	if not ok then
		slTerrainLog( "surface cache failed: " .. tostring( failure ) )
		slTerrainSave( {
			SchemaVersion = SL_MAP_CACHE_SCHEMA, CacheVersion = SL_MAP_CACHE_VERSION,
			State = "FAILED", WorldId = g_world and tonumber( g_world.id ) or 0,
			Error = tostring( failure )
		}, SL_MAP_CACHE_ROOT .. "surface-cache-status.json" )
	end
end

local SL_MAP_ORIGINAL_TERRAIN_LOAD = Load
function Load()
	local loaded = SL_MAP_ORIGINAL_TERRAIN_LOAD()
	if loaded then slTerrainTryBuildCache() end
	return loaded
end

local SL_MAP_ORIGINAL_TERRAIN_CREATE = Create
function Create( xMin, xMax, yMin, yMax, seed, data )
	local result = SL_MAP_ORIGINAL_TERRAIN_CREATE( xMin, xMax, yMin, yMax, seed, data )
	slTerrainTryBuildCache()
	return result
end

slTerrainLog( "terrain-context surface sampler v1 armed" )
