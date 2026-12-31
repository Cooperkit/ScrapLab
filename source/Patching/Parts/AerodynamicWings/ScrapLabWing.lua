-- A panel is one block wide (X). Its length runs toward the rounded
-- nose (+Y). The marked upper face is +Z.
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
local min, max, sqrt = math.min, math.max, math.sqrt

local function profile( incidence, peak, lift, drag )
    local offset = math.rad( incidence )
    return { sin = math.sin( offset ), cos = math.cos( offset ),
        peak = math.sin( math.rad( peak ) ), lift = lift, drag = drag }
end

local profiles = {
    Standard = profile( 3, 18, 1.2, 0.035 ),
    HighLift = profile( 6, 22, 1.5, 0.070 ),
    Symmetric = profile( 0, 16, 1.1, 0.025 )
}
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
    local foil = data and profiles[data.profile]
    if row and foil then
        active[self] = { shape = self.shape, offsets = row, foil = foil }
    end
end

function ScrapLabWing.server_onDestroy( self )
    active[self] = nil
    if not next( active ) then lastTick = nil end
end

ScrapLabWing.server_onRefresh = ScrapLabWing.server_onCreate
ScrapLabWing.server_onUnload = ScrapLabWing.server_onDestroy

-- Return chord and normal impulses per unit panel mass. Spanwise flow
-- contributes no lift. The smooth peak falls away in stall and reverse flow.
local function sample( foil, u, w, scale )
    local speed2 = u*u + w*w
    if speed2 < 0.0001 then return 0, 0 end
    local speed = sqrt( speed2 )
    local c, s = u/speed, -w/speed
    local x = (s*foil.cos + c*foil.sin) / foil.peak
    local cl = max( 0, c ) * foil.lift * (2*x / (1 + x*x))
    local reverse = min( 0, c )
    local cd = foil.drag + 0.08*cl*cl + 1.1*s*s + 0.3*reverse*reverse
    -- Limit a very fast tip's impulse. The second bound also leaves a
    -- dissipative margin after the quadratic energy term of a discrete step.
    local q = min( scale * min( speed2, 3600 ), 1.65 * cd * speed / (cl*cl + cd*cd) )
    return q * (cl*s - cd*c), q * (cl*c + cd*s)
end

local function accumulate( group, panel, scale )
    local shape, row = panel.shape, panel.offsets
    local rotation, center = shape.worldRotation, shape.worldPosition
    local axis, chord, normal = rotation*right, rotation*forward, rotation*up
    local r = center - group.center
    local omega = group.omega
    local motion = group.velocity + omega:cross( r )
    local u, w = motion:dot( chord ), motion:dot( normal )
    -- Each cell lies along the chord. omega x (d * chord) has normal
    -- component pitch*d and no forward component. Side flow has no lift.
    local pitch = omega:dot( axis )
    local fy, fz, mx = 0, 0, 0
    for i = 1, #row do
        local d = row[i]
        local n = w + pitch*d
        if u*u + n*n >= 0.0001 then
            local point = d == 0 and center or center + chord*d
            if not sm.physics.isPointInLiquid( point, group.world ) then
                local y, z = sample( panel.foil, u, n, scale )
                fy, fz, mx = fy+y, fz+z, mx+d*z
            end
        end
    end
    if fy == 0 and fz == 0 and mx == 0 then return end
    -- All profiles use the same thickness and density. Calibrate by the
    -- mass of a single wing cell, never by the weight of the whole aircraft.
    local mass = shape.mass / #row
    local impulse = chord*(fy*mass) + normal*(fz*mass)
    group.linear = group.linear + impulse
    group.angular = group.angular + r:cross( impulse ) + axis*(mx*mass)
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
    if not FlightEnabled or not active[self] then return end
    local tick = sm.game.getCurrentTick()
    if tick == lastTick then return end
    lastTick = tick
    -- qS = 1/2 rho v^2 A. The game-scale coefficient gives a bare
    -- standard panel ~23.5 units/s^2 upward at 20 units/s, level.
    local scale = 0.5 * 4.75 * block * block * timeStep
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
                if group then accumulate( group, panel, scale ) end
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
