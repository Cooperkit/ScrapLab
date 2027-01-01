-- A panel is one block wide (X). Its length runs toward the rounded
-- nose (+Y). The marked upper face tilts toward -Y from the grid's +Z.
ScrapLabWing = class()
ScrapLabWing.maxParentCount = 0
ScrapLabWing.maxChildCount = 0
ScrapLabWing.connectionInput = sm.interactable.connectionType.none
ScrapLabWing.connectionOutput = sm.interactable.connectionType.none

-- Patch Bay can park the simulation without touching a single saved shape.
local FlightEnabled = true
local block = sm.construction.constants.subdivideRatio
local right = sm.vec3.new( 1, 0, 0 )
local forward = sm.vec3.new( 0, 1, 0 )
local up = sm.vec3.new( 0, 0, 1 )
local zero = sm.vec3.new( 0, 0, 0 )
-- A block is 0.25 m. Pressure acts perpendicular to the airfoil, including
-- when moving backwards. +Y points at the nose and +Z is the marked face.
-- A positive pitch raises the nose and leans the normal toward -Y.
local abs, min, sqrt = math.abs, math.min, math.sqrt
local referenceHz = 40
local pressure = 0.5 * 2.75 * block * block
local minimumSpeed2 = 0.08 * 0.08
local overspeed2 = 600 * 600
local function pitched( degrees )
    local angle = math.rad( degrees )
    return { sine = math.sin( angle ), cosine = math.cos( angle ) }
end

-- Existing shapes retain their effective incidence. New shapes are physically
-- tilted by the full angle stored on the part, with no extra profile offset.
local profiles = { Standard = pitched( 3 ), HighLift = pitched( 6 ), Symmetric = pitched( 0 ) }
local angles = { [15] = pitched( 15 ), [30] = pitched( 30 ), [45] = pitched( 45 ) }
local sections = {}
for _, count in ipairs( { 1, 2, 4, 6 } ) do
    local row = {}
    for i = 1, count do row[i] = (i - (count + 1) * 0.5) * block end
    sections[count] = row
end

-- This table belongs to the wing class. Only loaded server instances join it.
-- Read each shape's current body each tick so welding and splitting need no
-- creation scans. Reuse the accumulator tables and drop all references on exit.
local active, groups, pool = {}, {}, {}
local lastTick

function ScrapLabWing.server_onCreate( self )
    active[self] = nil
    if not FlightEnabled then return end
    local data = self.data
    local row = data and sections[data.length]
    local foil = data and (data.profile == "Angled" and angles[data.angle] or profiles[data.profile])
    if row and foil then
        active[self] = { shape = self.shape, offsets = row, foil = foil, last = {}, recover = {} }
    end
end

function ScrapLabWing.server_onDestroy( self )
    active[self] = nil
    if not next( active ) then lastTick = nil end
end

ScrapLabWing.server_onRefresh = ScrapLabWing.server_onCreate
ScrapLabWing.server_onUnload = ScrapLabWing.server_onDestroy

-- The scalar impulse on one square cell at the reference tick rate is
-- 1/2 rho A vNormal |vNormal|. Keep only the previous scalar per cell.
-- A rapid increase is rate limited. Falling pressure and flow reversal
-- release immediately, so old pressure never pushes a wing along its motion.
local function cellImpulse( panel, i, flow, speed2, mass, dt, continuous )
    local target = pressure * flow * abs( flow )
    local old = continuous and panel.last[i] or 0
    if old * target < 0 then old = 0 end
    local magnitude = abs( target )
    if magnitude > abs( old ) then
        magnitude = min( magnitude, abs( old ) + 72 * dt * sqrt( speed2 ) )
    end
    -- Never reverse a cell's normal velocity in one step. The limit only
    -- matters on very light panels, hard impacts and fast rotating tips.
    local sign = flow < 0 and -1 or 1
    return sign * min( magnitude * (referenceHz * dt), mass * abs( flow ) )
end

local function accumulate( group, panel, dt, tick )
    local shape, row = panel.shape, panel.offsets
    local rotation, center = shape.worldRotation, shape.worldPosition
    local axis, chord, top = rotation*right, rotation*forward, rotation*up
    local r = center - group.center
    local omega = group.omega
    local motion = group.velocity + omega:cross( r )
    local u, v, w = motion:dot( axis ), motion:dot( chord ), motion:dot( top )
    local pitch, yaw = omega:dot( axis ), omega:dot( top )
    local c, s = panel.foil.cosine, panel.foil.sine
    local mass = shape.mass / #row
    local continuous = panel.tick == tick - 1 and panel.body == group.body.id
    panel.tick, panel.body = tick, group.body.id

    local total, moment = 0, 0
    for i = 1, #row do
        local d = row[i]
        -- Velocity at center + d * chord includes the local spin of the
        -- panel. A long control surface must behave like mounted singles.
        local side, vertical = u - yaw*d, w + pitch*d
        local speed2 = side*side + v*v + vertical*vertical
        local flow = v*s - vertical*c
        local impulse = 0
        if speed2 > overspeed2 then
            panel.recover[i] = tick + 10 * referenceHz
        elseif speed2 > minimumSpeed2 and abs( flow ) > 1e-7 and
                (not panel.recover[i] or tick >= panel.recover[i]) then
            local point = d == 0 and center or center + chord*d
            if not sm.physics.isPointInLiquid( point, group.world ) then
                impulse = cellImpulse( panel, i, flow, speed2, mass, dt, continuous )
                total = total + impulse
                moment = moment + d*impulse
            end
        end
        panel.last[i] = impulse / (referenceHz * dt)
    end
    if total == 0 and moment == 0 then return end
    -- (r + d*chord) x J. The chord component is parallel to the offset
    -- and cancels in the second term. Accumulate each moment exactly once.
    local impulse = top*(total*c) - chord*(total*s)
    group.linear = group.linear + impulse
    group.angular = group.angular + r:cross( impulse ) + axis*(moment*c)
end

local function snapshot( body )
    if not body:isDynamic() or body:isOnLift() or body:isOnVirtualLift() then return false end
    local v, w = body.velocity, body.angularVelocity
    if v:length2() < 1e-10 and w:length2() < 1e-10 then return false end
    local slot = table.remove( pool ) or {}
    slot.body, slot.velocity, slot.omega = body, v, w
    slot.center, slot.world = body.centerOfMassPosition, body:getWorld()
    slot.linear, slot.angular = zero, zero
    return slot
end

function ScrapLabWing.server_onFixedUpdate( self, timeStep )
    if not FlightEnabled or not active[self] or timeStep <= 0 then return end
    local tick = sm.game.getCurrentTick()
    if tick == lastTick then return end
    lastTick = tick
    for owner, panel in pairs( active ) do
        if sm.exists( panel.shape ) then
            local body = panel.shape.body
            if body and sm.exists( body ) then
                local key = body.id
                local group = groups[key]
                if group == nil then
                    group = snapshot( body )
                    groups[key] = group
                end
                if group then accumulate( group, panel, timeStep, tick ) end
            end
        else
            active[owner] = nil
        end
    end
    -- Apply at the center of mass. The offset moment was already summed.
    for key, group in pairs( groups ) do
        if group then
            if group.linear:length2() > 1e-14 then sm.physics.applyImpulse( group.body, group.linear, true ) end
            if group.angular:length2() > 1e-14 then sm.physics.applyTorque( group.body, group.angular, true ) end
            group.body, group.velocity, group.omega = nil, nil, nil
            group.center, group.world, group.linear, group.angular = nil, nil, nil, nil
            if #pool < 128 then pool[#pool+1] = group end
        end
        groups[key] = nil
    end
end
