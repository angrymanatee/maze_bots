extends AIController3D

var _get_obs: Callable
var _pop_reward: Callable


func init_bridge(get_obs: Callable, pop_reward: Callable) -> void:
	_get_obs = get_obs
	_pop_reward = pop_reward


func get_obs() -> Dictionary:
	return {"obs": _get_obs.call()}


func get_reward() -> float:
	return _pop_reward.call()
