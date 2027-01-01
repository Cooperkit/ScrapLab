dofile( "$SURVIVAL_DATA/Scripts/game/interactables/ResourceContainer.lua" )

-- The base class uses ContainerSize for storage, pickup and effects.
-- Its attached trigger measures the actual shape and advertises resourceCollector
-- to both sizes of Refinebot.
MiniResourceCollector = class( ResourceContainer )
local WIDTH, HEIGHT = 3, 3
local CENTER_Y = -0.1
local BLOCK = 0.25
-- Irregular scrap tips intersect at the stock rack's one-block pitch.
-- Retain the full length (local Y). Only the seated display gets thinner.
local PITCH = 1.08
local ROD = sm.vec3.new( 0.875, 1, 0.875 ) * BLOCK
MiniResourceCollector.ContainerSize = WIDTH * HEIGHT

function MiniResourceCollector.client_onCreate( self )
	ResourceContainer.client_onCreate( self )
	for _, item in ipairs( self.cl.harvestItems ) do item.effect:setScale( ROD ) end
end

function MiniResourceCollector.cl_n_addPickupItem( self, params )
	ResourceContainer.cl_n_addPickupItem( self, params )
	if params.showRenderable then
		-- Match the end of the native pickup interpolation to the seated stick.
		self.cl.harvestItems[params.slotIndex + 1].targetScale = ROD
	end
end

function MiniResourceCollector.calculateSlotItemOffset( self, slot )
	local column, row = slot % WIDTH, math.floor( slot / WIDTH )
	local position = sm.vec3.new( ( column - 1 ) * PITCH, ( row - 1 ) * PITCH + CENTER_Y, 0 ) * BLOCK
	local rotation = sm.vec3.getRotation( sm.vec3.new( 0, 0, 1 ), sm.vec3.new( 0, 1, 0 ) )
	return position, rotation
end

function MiniResourceCollector.cl_getRaycastSlot( self )
	local hit, result = sm.localPlayer.getRaycast( 7.5 )
	if not hit then return 0 end
	local point = self.shape:transformPoint( result.pointWorld ) * 4
	-- The collision box ends at +/-3. Aim at the ends of the eight-block
	-- resources one block closer to the viewer, including at oblique angles.
	if math.abs( point.z ) >= 2.999 then
		local towardEye = self.shape:transformPoint( result.originWorld ) * 4 - point
		if math.abs( towardEye.z ) > 0.001 then
			point = point + towardEye * math.min( 1, 1 / math.abs( towardEye.z ) )
		end
	end
	local column = math.max( 0, math.min( WIDTH - 1, math.floor( point.x / PITCH + 1.5 ) ) )
	local row = math.max( 0, math.min( HEIGHT - 1, math.floor( ( point.y - CENTER_Y ) / PITCH + 1.5 ) ) )
	return row * WIDTH + column
end

function MiniResourceCollector.sv_n_takeHarvest( self, params, player )
	local slot = type( params ) == "table" and params.slotIndex
	if type( slot ) ~= "number" or slot % 1 ~= 0 or slot < 0 or slot >= self.ContainerSize then return end
	local rack = self.interactable:getContainer( 0 )
	if rack and rack:getItem( slot ).quantity > 0 and player:getCarry():isEmpty() then
		ResourceContainer.sv_n_takeHarvest( self, params, player )
	end
end

function MiniResourceCollector.sv_e_receiveItem( self, params )
	if not params.player or params.quantityA ~= 1 then return end
	local carry = params.player:getCarry()
	if carry and carry:getItem( 0 ).uuid == params.itemA then
		params.containerA = carry
		ResourceContainer.sv_e_receiveItem( self, params )
	end
end

-- The normal collector shifts every following slot. In a partial rack a
-- refinery can leave several gaps in one tick. Only transact occupied rods.
function MiniResourceCollector.sv_rearrangeContents( self )
	local rack = self.interactable:getContainer( 0 )
	local write = 0
	for read = 0, self.ContainerSize - 1 do
		local item = rack:getItem( read )
		if item.quantity > 0 then
			if write < read then
				if not sm.container.beginTransaction() then break end
				sm.container.spendFromSlot( rack, read, item.uuid, 1, true )
				sm.container.collectToSlot( rack, write, item.uuid, 1, true )
				if not sm.container.endTransaction() then break end
			end
			write = write + 1
		end
	end
	self.sv.lastRearranged = sm.game.getCurrentTick()
	self.network:sendToClients( "cl_n_updateRearrange" )
end

function MiniResourceCollector.client_onDestroy( self )
	if not self.cl then return end
	for _, group in ipairs( { self.cl.harvestItems, self.cl.pickupItems } ) do
		for _, item in ipairs( group ) do
			item.effect:stop()
			item.effect:destroy()
		end
	end
	self.cl = nil
end
