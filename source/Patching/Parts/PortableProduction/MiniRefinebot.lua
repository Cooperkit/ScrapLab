dofile( "$SURVIVAL_DATA/Scripts/game/interactables/Refinery.lua" )
dofile( "$SURVIVAL_DATA/Scripts/ScrapLab/Parts/PortableProduction/PortablePort.lua" )
local PortablePort = ScrapLabPortablePort

-- The connector is a visual on a real pipe opening. Never let a failed
-- visual interrupt a machine tick, placement animation or native cleanup.
local function updatePort( self, action, data )
	local fn = PortablePort and PortablePort[action]
	local ok, err = pcall( fn, self, data )
	if not ok then
		local state = action == "sync" and self.sv or self.cl
		if state.portWarning ~= action then
			state.portWarning = action
			sm.log.warning( "Mini Refinebot connector " .. action .. " failed", tostring( err ) )
		end
	end
end

-- The installed class owns the one-rod input (1), five output slots (0),
-- recipes, atomic transfers, pipe graph, erase protection and inventory GUI.
MiniRefinebot = class( Refinery )

function MiniRefinebot.sv_init( self )
	Refinery.sv_init( self )
	self.sv.portableRetracted = nil
	self.sv.nextPortCheck = 0
	-- The adjacent mini rack is centred four blocks left of the machine.
	-- Both rack sizes advertise the same resourceCollector trigger data.
	sm.areaTrigger.destroy( self.sv.areaTrigger )
	self.sv.areaTrigger = sm.areaTrigger.createAttachedBox( self.interactable,
		sm.vec3.new( 0.5, 0.5, 0.5 ), sm.vec3.new( -1, 0, 0 ),
		sm.quat.identity(), sm.areaTrigger.filter.areaTrigger )
	self.sv.areaTrigger:bindOnExit( "sv_t_exitRefresh" )
end

function MiniRefinebot.server_onRefresh( self )
	Refinery.server_onRefresh( self )
	self.network:setClientData( nil, 1 )
end

function MiniRefinebot.sv_e_receiveItem( self, params )
	-- A handoff can race automatic loading. Read the sender's current carry
	-- container on the server and leave the item alone if the inlet filled.
	local input = self:getInputContainer()
	if not input or not input:isEmpty() or not params.player or params.quantityA ~= 1 then return end
	local carry = params.player:getCarry()
	if carry and carry:getItem( 0 ).uuid == params.itemA then
		params.containerA = carry
		Refinery.sv_e_receiveItem( self, params )
	end
end

function MiniRefinebot.server_onFixedUpdate( self, dt )
	local running = self.sv.isProducing
	Refinery.server_onFixedUpdate( self, dt )
	-- The stock start/finish RPCs go to current observers. A retained snapshot
	-- also lets a client entering the cell seek directly into the active clip.
	if self.sv.isProducing ~= running then
		local snapshot = { running = self.sv.isProducing }
		if snapshot.running then
			snapshot.startTick = sm.game.getCurrentTick()
			snapshot.harvest = self:getInputContainer():getItem( 0 ).uuid
		end
		self.network:setClientData( snapshot, 1 )
	end
	local tick = sm.game.getCurrentTick()
	if tick >= self.sv.nextPortCheck then
		self.sv.nextPortCheck = tick + 10
		updatePort( self, "sync" )
	end
end

local materials = {
	[tostring( ITEMS.obj_harvest_wood )]   = { work = "workWoodEffect",  result = "scrapWoodEffect" },
	[tostring( ITEMS.obj_harvest_wood2 )]  = { work = "workWoodEffect",  result = "woodEffect" },
	[tostring( ITEMS.obj_harvest_stone )]  = { work = "workStoneEffect", result = "scrapStoneEffect" },
	[tostring( ITEMS.obj_harvest_metal )]  = { work = "workMetalEffect", result = "scrapMetalEffect" },
	[tostring( ITEMS.obj_harvest_metal2 )] = { work = "workMetalEffect", result = "metalEffect" }
}

function MiniRefinebot.client_onCreate( self )
	Refinery.client_onCreate( self )
	local cl = self.cl
	-- Stock emitters use +Z up and +X inwards. The compact mechanism has
	-- +Y up and feeds towards -Z. Translate the grinding effects to the bite.
	local rotation = sm.quat.angleAxis( math.pi / 2, sm.vec3.new( 0, 1, 0 ) ) * sm.quat.rotNegX90()
	local bite = sm.vec3.new( 0, -0.35, 1.6 ) * 0.25
	local scale = sm.vec3.one() * 0.45
	for _, name in ipairs( { "startEffect", "workWoodEffect", "workStoneEffect", "workMetalEffect",
		"scrapWoodEffect", "woodEffect", "scrapStoneEffect", "scrapMetalEffect", "metalEffect" } ) do
		cl[name]:setScale( scale )
		cl[name]:setOffsetRotation( rotation )
		cl[name]:setOffsetPosition( bite )
	end
	for _, material in pairs( materials ) do
		cl[material.result .. "Log"]:setScale( scale )
	end
	cl.suckStartEffect:setScale( scale )
	cl.suckFinishEffect:setScale( scale )
	updatePort( self, "create" )
end

function MiniRefinebot.client_onDestroy( self )
	if not self.cl then return end
	-- The GUI close callback clears cl.gui synchronously on some clients.
	local gui = self.cl.gui
	self.cl.gui = nil
	if gui and sm.exists( gui ) then
		if gui:isActive() then gui:close() end
		if sm.exists( gui ) then gui:destroy() end
	end
	updatePort( self, "destroy" )
	Refinery.client_onDestroy( self )
	self.cl = nil
end

local function rest( self )
	local cl = self.cl
	if cl.isProducing and cl.stage ~= cl.animations.finish then
		cl.suckStartEffect:stop()
		cl.startEffect:stop()
		if cl.material then cl[cl.material.work]:stop() end
	end
	cl.playUnpackEffect = false
	cl.isProducing = false
	cl.productionProgress = 0
	cl.stage, cl.harvest, cl.material, cl.workStarted = nil, nil, nil, nil
	cl.harvestEffect:stop()
	self:cl_setAnimation( cl.animations.unpack, 1 )
	self.interactable:setAnimProgress( cl.currentAnimation, 1 )
end

function MiniRefinebot.client_onRefresh( self )
	local retracted = self.cl and self.cl.portRetracted
	self:client_onDestroy()
	self:client_onCreate()
	rest( self )
	updatePort( self, "receive", { portableRetracted = retracted } )
end

function MiniRefinebot.cl_n_setIsProducing( self, params )
	local cl = self.cl
	if not cl or cl.isProducing == params.isProducing then return end
	if params.isProducing then
		cl.playUnpackEffect = false
		Refinery.cl_n_setIsProducing( self, params )
	else
		rest( self )
	end
end

function MiniRefinebot.client_onClientDataUpdate( self, data, channel )
	local cl = self.cl
	if not cl then return end
	if channel == 2 or ( data and data.portableRetracted ~= nil ) then
		updatePort( self, "receive", data )
		return
	end
	-- A nil snapshot mutes the stock unpack sound on reload. It is not a
	-- stop command and must not jump the placement clip to its last frame.
	Refinery.client_onClientDataUpdate( self, data, channel )
	if data and data.running then
		self:cl_n_setIsProducing( { isProducing = true } )
		local elapsed = math.max( 0, sm.game.getServerTick() - data.startTick ) / 40
		cl.productionProgress = math.max( cl.productionProgress, math.min( elapsed / cl.productionTime, 1 ) )
		cl.harvest = data.harvest
		if elapsed >= cl.productionTime then
			cl.stage = cl.animations.finish
			cl.harvestEffect:stop()
			self:cl_setAnimation( cl.stage, 1 )
			self.interactable:setAnimProgress( cl.stage.name, 1 )
		end
	elseif data and data.running == false then
		rest( self )
	end
end

function MiniRefinebot.cl_n_finishProduction( self, params )
	if not self.cl then return end
	-- A destination can disappear between a committed transfer and its visual.
	-- Keep the native route (including ScrapLab's optional wireless adapter).
	if params then
		local targets = {}
		for _, target in ipairs( params.effectTargets ) do
			if sm.exists( target ) then targets[#targets + 1] = target end
		end
		if #targets > 0 then
			local ok, err = pcall( Refinery.cl_n_finishProduction, self, { effectTargets = targets, item = params.item } )
			if not ok then sm.log.warning( "Mini Refinebot pipe effect skipped", err ) end
		end
	end
	rest( self )
end

local function feed( self, progress )
	local cl = self.cl
	if not cl.material then
		local input = self:getInputContainer()
		if not cl.harvest and input and not input:isEmpty() then cl.harvest = input:getItem( 0 ).uuid end
		cl.material = materials[tostring( cl.harvest )]
		if not cl.material then return end -- The input may replicate after the start RPC.
		cl.harvestEffect:setParameter( "uuid", cl.harvest )
		cl.harvestEffect:setParameter( "Color", sm.shape.getShapeTypeColor( cl.harvest ) )
	end
	-- Four clamp strokes in the work clip. Pull fastest under pressure,
	-- keeping the inside end fixed to rendable_jnt and full cross-section.
	local phase = 8 * math.pi * progress
	local consumed = progress + 0.65 * math.sin( phase ) / (8 * math.pi)
	local scale = 0.25 * math.max( 0.01, 1 - consumed )
	cl.harvestEffect:setScale( sm.vec3.new( 0.25, scale, 0.25 ) )
	cl.harvestEffect:setOffsetPosition( sm.vec3.new( 0, 4 * scale, 0 ) )
	if not cl.harvestEffect:isPlaying() then cl.harvestEffect:start() end
end

function MiniRefinebot.client_onUpdate( self, dt )
	local cl = self.cl
	if not cl then return end
	cl.pipeEffectPlayer:update( dt )
	if cl.playUnpackEffect then
		cl.unpackEffect:start()
		cl.playUnpackEffect = false
	end
	local clips = cl.animations
	if not cl.isProducing then
		if clips.unpack.playProgress < 1 then self:cl_updateAnimation( dt ) end
		return
	end
	-- Use one timeline so a long frame carries into the next clip without
	-- delaying the final bite. A blocked output holds the finished pose.
	if cl.productionProgress >= 1 then return end
	cl.productionProgress = math.min( 1, cl.productionProgress + dt / cl.productionTime )
	local elapsed = cl.productionProgress * cl.productionTime
	local clip = clips.start
	if elapsed >= clip.playTime then
		elapsed = elapsed - clip.playTime
		clip = clips.use
		if elapsed >= clip.playTime then
			elapsed = elapsed - clip.playTime
			clip = clips.finish
		end
	end
	local t = math.min( 1, elapsed / clip.playTime )
	local entering = clip ~= cl.stage
	if entering then self:cl_setAnimation( clip, t ) end
	clip.playProgress = t
	self.interactable:setAnimProgress( clip.name, t )
	if clip == clips.finish then
		if entering then
			cl.harvestEffect:stop()
			cl.suckFinishEffect:start()
			if cl.material then
				cl[cl.material.result]:start()
				cl[cl.material.result .. "Log"]:start()
			end
		end
	else
		feed( self, clip == clips.start and 0 or t )
		if clip == clips.start and entering then
			cl.suckStartEffect:start()
			cl.startEffect:start()
		elseif clip == clips.use and cl.material and not cl.workStarted then
			cl[cl.material.work]:start()
			cl.workStarted = true
		end
	end
	cl.stage = clip
end
