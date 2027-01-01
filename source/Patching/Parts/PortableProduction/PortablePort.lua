-- The parent part owns the only opening and the only output inventory.
-- Two invisible-in-inventory shapes reference the game's own connector FBXs.
-- Scrap Mechanic loads Lua scripts for their side effects. Keep the table
-- stable if this file is included again by another instance or a refresh.
ScrapLabPortablePort = ScrapLabPortablePort or {}
local Port = ScrapLabPortablePort
local pipes = { ["a34d9af0-4ba0-431d-b647-2d5435ecf138"] = true } -- wireless straight
for _, id in ipairs( PipeUuids or {} ) do
    pipes[tostring( id )] = true
end

function Port.sync( self )
    local sv = self.sv
    -- Keep the shutter closed when idle or flush against a chest's own
    -- collar. Only a physical pipe socket has room for the extended nose.
    local retracted = true
    for _, other in ipairs( self.shape:getPipedNeighbours() ) do
        if sm.exists( other ) and ( pipes[tostring( other:getShapeUuid() )] or other:isPipe() ) then
            retracted = false
            break
        end
    end
    if sv.portableRetracted ~= retracted then
        self.network:setClientData( { portableRetracted = retracted }, 2 )
        sv.portableRetracted = retracted
    end
end

local function setState( self, retracted )
    local cl = self.cl
    if cl.portRetracted == retracted then return end
    local port = self.data.port
    cl.port:setParameter( "uuid", sm.uuid.new( retracted and port.retracted or port.extended ) )
    cl.port:setParameter( "Color", sm.color.new( "df7f01ff" ) )
    cl.portRetracted = retracted
end

function Port.create( self )
    local port = self.data.port
    local effect = sm.effect.createEffect( "ShapeRenderable", self.interactable )
    self.cl.port = effect
    self.cl.portRetracted = nil
    effect:setScale( sm.vec3.one() * ( 0.25 * port.scale ) )
    effect:setOffsetPosition( sm.vec3.new( port.origin[1], port.origin[2], port.origin[3] ) * 0.25 )
    -- Roll the native socket's +X shutter stripe upright, then point its
    -- +Y normal through the back (-Z), opposite the feed rollers.
    local roll = sm.quat.angleAxis( math.pi / 2, sm.vec3.new( 0, 1, 0 ) )
    effect:setOffsetRotation( sm.quat.rotNegX90() * roll )
    setState( self, true )
    effect:start()
end

function Port.receive( self, data )
    if data and data.portableRetracted ~= nil then
        if not self.cl.port then Port.create( self ) end
        setState( self, data.portableRetracted )
    end
end

function Port.destroy( self )
    if self.cl and self.cl.port then
        self.cl.port:stop()
        self.cl.port:destroy()
        self.cl.port = nil
    end
end
